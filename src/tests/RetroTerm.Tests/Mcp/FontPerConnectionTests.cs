//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using RetroTerm.Mcp;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Mcp;

/// <summary>
/// The font per connection (Ronny, 29 November 2026): the one rule in TerminalFontChoices, what
/// CONNSAVE, CONNECT, terminal_open and FONT do with it, and the migration that keeps the look of
/// connections saved before the setting existed. The window's Font box and the drawing are in
/// Avalonia\FontPerConnectionRenderTests and Avalonia\FontBoxTests; CommandSurfaceEquivalenceTests
/// checks the font argument on both surfaces with the rest.
/// </summary>
public sealed class FontPerConnectionTests : IDisposable
{
    private readonly string _tempScripts;
    private readonly string _tempConfig;

    public FontPerConnectionTests()
    {
        _tempScripts = Path.Combine(Path.GetTempPath(), "RetroTermFont-" + Guid.NewGuid().ToString("N"));
        _tempConfig = Path.Combine(Path.GetTempPath(), "RetroTermFont-" + Guid.NewGuid().ToString("N") + ".json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempScripts))
        {
            Directory.Delete(_tempScripts, recursive: true);
        }
        if (File.Exists(_tempConfig))
        {
            File.Delete(_tempConfig);
        }
    }

    private (CommandRegistry Registry, ConfigurationManager Manager, List<ConnectionFactory.ConnectionParameters> Opened) Commands()
    {
        var manager = new ConfigurationManager(_tempConfig);
        var registry = new CommandRegistry();
        var opened = new List<ConnectionFactory.ConnectionParameters>();
        BuiltinCommands.RegisterAll(registry);
        ConnectionCommands.RegisterAll(registry, manager, p =>
        {
            opened.Add(p);
            return new InMemoryConnection();
        });
        return (registry, manager, opened);
    }

    [Theory]
    [InlineData("IBM-3278-2", "TrueType", "TrueType,IBM 3191")]
    [InlineData("IBM-3279-5", "TrueType", "TrueType,IBM 3191")]
    [InlineData("IBM-3278-2-E", "TrueType", "TrueType,IBM 3191")]
    [InlineData("IBM-DYNAMIC", "TrueType", "TrueType,IBM 3191")]
    [InlineData("TDV2200", "TDV 2200 ROM", "TDV 2200 ROM,TrueType")]
    [InlineData("tdv2215", "TDV 2215 ROM", "TDV 2215 ROM,TrueType")]
    [InlineData("VT100", "TrueType", "TrueType")]
    [InlineData("TDV1200", "TrueType", "TrueType")]
    [InlineData("IBM-3287-1", "TrueType", "TrueType")]
    [InlineData("IBM-1403", "TrueType", "TrueType")]
    [InlineData(null, "TrueType", "TrueType")]
    public void EachTerminalOffersItsFontsWithItsDefaultFirst(string? terminal, string expectedDefault, string expectedOffered)
    {
        Assert.Equal(expectedDefault, TerminalFontChoices.DefaultFor(terminal));
        Assert.Equal(expectedOffered, string.Join(",", TerminalFontChoices.Offered(terminal)));
    }

    [Fact]
    public void AFontTheTerminalDoesNotOfferIsRefusedByName()
    {
        Assert.Equal("'font' IBM 3191 is not a font of VT100; it offers TrueType",
            TerminalFontChoices.Check("VT100", "IBM 3191", out string? none));
        Assert.Null(none);
        Assert.Null(TerminalFontChoices.Check("IBM-3278-2", "ibm 3191", out string? font));
        Assert.Equal(TerminalFontChoices.Ibm3191, font);

        // A stored font the terminal does not offer draws in the terminal's default.
        Assert.Equal(TerminalFontChoices.TrueType, TerminalFontChoices.Resolve("VT100", TerminalFontChoices.Ibm3191));
        Assert.Equal(TerminalFontChoices.Tdv2200Rom, TerminalFontChoices.Resolve("TDV2200", null));
    }

    [Fact]
    public void SavedConnectionsFromBeforeTheSettingKeepTheirLook()
    {
        // Version 1 records, no font: a 3270 display drew in the IBM 3191 font, so it is given that;
        // every other type drew in its default and is left with no font.
        var display = new HostConfiguration { EmulatorType = "IBM-3278-4", SettingsVersion = 1 };
        var tdv = new HostConfiguration { EmulatorType = "TDV2200", SettingsVersion = 1 };
        var vt = new HostConfiguration { EmulatorType = "VT100", SettingsVersion = 1 };
        var chosen = new HostConfiguration { EmulatorType = "IBM-3278-2", SettingsVersion = 1, Font = TerminalFontChoices.TrueType };
        var current = new HostConfiguration { EmulatorType = "IBM-3278-2", SettingsVersion = ConfigurationManager.CurrentSettingsVersion };
        var list = new List<HostConfiguration> { display, tdv, vt, chosen, current };

        Assert.True(ConfigurationManager.MigrateSettings(list));

        Assert.Equal(TerminalFontChoices.Ibm3191, display.Font);
        Assert.Null(tdv.Font);
        Assert.Null(vt.Font);
        Assert.Equal(TerminalFontChoices.TrueType, chosen.Font);

        // A connection made by this build has no font and is new: it gets the new default.
        Assert.Null(current.Font);
        for (int i = 0; i < list.Count; i++)
        {
            Assert.Equal(ConfigurationManager.CurrentSettingsVersion, list[i].SettingsVersion);
        }

        // Once only: run again, nothing changes.
        Assert.False(ConfigurationManager.MigrateSettings(list));
    }

    [Fact]
    public async Task AnImportedOldFileIsMigratedToo()
    {
        string import = Path.Combine(Path.GetTempPath(), "RetroTermFontImport-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            await File.WriteAllTextAsync(import, "[{\"name\":\"tk5\",\"protocol\":\"TN3270\",\"emulatorType\":\"IBM-3278-2\",\"settingsVersion\":1}]",
                TestContext.Current.CancellationToken);
            var manager = new ConfigurationManager(_tempConfig);
            await manager.ImportAsync(import);
            Assert.Equal(TerminalFontChoices.Ibm3191, ConnectionCommands.FindByName(manager, "tk5")!.Font);
        }
        finally
        {
            File.Delete(import);
        }
    }

    [Fact]
    public async Task ConnSaveStoresTheFontRefusesOneTheTerminalLacksAndConnShowPrintsIt()
    {
        var (registry, manager, _) = Commands();
        using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");

        var created = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
            .Set("name", "tk5").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
            .Set("font", "ibm 3191"), TestContext.Current.CancellationToken);
        Assert.True(created.Success, created.Error);
        var saved = ConnectionCommands.FindByName(manager, "tk5")!;
        Assert.Equal(TerminalFontChoices.Ibm3191, saved.Font);
        Assert.Equal(TerminalFontChoices.Ibm3191, saved.ToConnectionParameters().Font);

        var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "tk5"), TestContext.Current.CancellationToken);
        Assert.Contains("font: IBM 3191\n", shown.Output, StringComparison.Ordinal);

        // A VT100 offers only TrueType: refused by name, nothing saved.
        var refused = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
            .Set("name", "vt").Set("host", "localhost").Set("emulator", "VT100").Set("font", "TDV 2200 ROM"),
            TestContext.Current.CancellationToken);
        Assert.False(refused.Success);
        Assert.Equal("'font' TDV 2200 ROM is not a font of VT100; it offers TrueType", refused.Error);
        Assert.Null(ConnectionCommands.FindByName(manager, "vt"));

        // The terminal changed to one that does not offer the stored font: the font is cleared.
        var changed = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
            .Set("name", "tk5").Set("protocol", "telnet").Set("emulator", "TDV2200"), TestContext.Current.CancellationToken);
        Assert.True(changed.Success, changed.Error);
        Assert.Null(saved.Font);
        shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "tk5"), TestContext.Current.CancellationToken);
        Assert.Contains("font: TDV 2200 ROM (the terminal's default)\n", shown.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectPutsTheFontOnTheTabAndAConnectionWithoutOneGetsTheDefault()
    {
        var (registry, _, _) = Commands();
        var emulator = new Ibm3270Emulator(2);
        int changes = 0;
        emulator.FontChanged += () => changes++;
        using var session = new TerminalSession(emulator, "test");

        var connected = await registry.ExecuteAsync("CONNECT", session, new CommandArgs()
            .Set("protocol", "tn3270").Set("host", "tk5.lab").Set("font", "IBM 3191"), TestContext.Current.CancellationToken);
        Assert.True(connected.Success, connected.Error);
        Assert.Equal(TerminalFontChoices.Ibm3191, emulator.Font);
        Assert.Equal(1, changes);

        await registry.ExecuteAsync("DISCONNECT", session, new CommandArgs(), TestContext.Current.CancellationToken);
        connected = await registry.ExecuteAsync("CONNECT", session, new CommandArgs()
            .Set("protocol", "tn3270").Set("host", "tk5.lab"), TestContext.Current.CancellationToken);
        Assert.True(connected.Success, connected.Error);
        Assert.Equal(TerminalFontChoices.TrueType, emulator.Font);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task TheFontCommandChangesAnOpenTabAndRefusesAFontItsTerminalLacks()
    {
        var (registry, _, _) = Commands();
        var emulator = RetroTerm.Core.Configuration.EmulatorFactory.CreateEmulator("TDV2200", 80, 25);
        using var session = new TerminalSession(emulator, "test");

        var listed = await registry.ExecuteAsync("FONT", session, new CommandArgs(), TestContext.Current.CancellationToken);
        Assert.True(listed.Success, listed.Error);
        Assert.Equal("font: TDV 2200 ROM, no size: drawn dot for dot (TDV2200 offers TDV 2200 ROM, TrueType and any installed monospaced font; the default is TDV 2200 ROM)", listed.Output);

        var changed = await registry.ExecuteAsync("FONT", session, new CommandArgs().Set("name", "TrueType"), TestContext.Current.CancellationToken);
        Assert.True(changed.Success, changed.Error);
        Assert.Equal(TerminalFontChoices.TrueType, emulator.Font);

        var refused = await registry.ExecuteAsync("FONT", session, new CommandArgs().Set("name", "IBM 3191"), TestContext.Current.CancellationToken);
        Assert.False(refused.Success);
        Assert.Equal("'font' IBM 3191 is not a font of TDV2200; it offers TDV 2200 ROM, TrueType", refused.Error);
        Assert.Equal(TerminalFontChoices.TrueType, emulator.Font);
    }

    [Fact]
    public async Task TerminalOpenTakesTheFontAndRefusesOneTheTerminalLacks()
    {
        using var sessions = new InProcessSessionHost(_ => new InMemoryConnection());
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var provider = new RetroTermToolProvider(sessions, registry, new ScriptLibrary(_tempScripts), new ConfigurationManager(_tempConfig));

        var result = await provider.CallToolAsync("terminal_open",
            Args(("protocol", "tn3270"), ("host", "tk5.lab"), ("font", "IBM 3191")), TestContext.Current.CancellationToken);
        Assert.NotEqual(true, result.IsError);
        var session = sessions.GetSession(SessionId(result))!;
        Assert.Equal(TerminalFontChoices.Ibm3191, session.Emulator.Font);

        var refused = await provider.CallToolAsync("terminal_open",
            Args(("protocol", "telnet"), ("host", "nd.lab"), ("emulator", "VT100"), ("font", "IBM 3191")), TestContext.Current.CancellationToken);
        Assert.True(refused.IsError ?? false);
        Assert.Equal("terminal_open: 'font' IBM 3191 is not a font of VT100; it offers TrueType", Text(refused));

        // The argument and its words are the one declaration every surface uses.
        var declared = RetroTermToolProvider.DeclaredArguments("terminal_open")!;
        bool found = false;
        for (int i = 0; i < declared.Count; i++)
        {
            if (declared[i].Name == TerminalFontChoices.FontArgument)
            {
                found = true;
                // No fixed word list any more: any installed monospaced font is taken too (30 November 2026).
                Assert.True(declared[i].AllowedValues == null || declared[i].AllowedValues!.Count == 0);
            }
        }

        Assert.True(found, "terminal_open has no font argument");
    }

    private static string Text(CallToolResult result)
    {
        Assert.NotEmpty(result.Content);
        return Assert.IsType<TextContentBlock>(result.Content[0]).Text;
    }

    private static Dictionary<string, JsonElement> Args(params (string Name, object Value)[] pairs)
    {
        var args = new Dictionary<string, JsonElement>();
        for (int i = 0; i < pairs.Length; i++)
        {
            args[pairs[i].Name] = JsonSerializer.SerializeToElement(pairs[i].Value);
        }
        return args;
    }

    private static Guid SessionId(CallToolResult result)
    {
        string text = Text(result);
        const string prefix = "sessionId: ";
        int start = text.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        int end = text.IndexOf('\n', start);
        return Guid.Parse(text.AsSpan(start, end - start));
    }
}
