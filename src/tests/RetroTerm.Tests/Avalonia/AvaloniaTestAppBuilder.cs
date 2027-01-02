//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Skia;

// WITHOUT this attribute the AvaloniaFact runner never uses our TestApp — the tests
// ran against a bare default Application with NO styles, so no control ever had a
// template and template-level bugs (invisible derived controls, bad selectors) were
// invisible to the suite (found 2026-08-05).
[assembly: AvaloniaTestApplication(typeof(RetroTerm.Tests.Avalonia.AvaloniaTestAppBuilder))]

// ONE Application and ONE UI dispatcher for the whole test assembly - the model every headless
// test here was written and proved under with Avalonia 11. Avalonia 12 changed the default to
// PerTest, and PerTest has a race this suite hits: before each test the headless session calls
// Dispatcher.ResetBeforeUnitTests(), which sets the process-wide UI dispatcher to null, and the
// NEXT thread to read Dispatcher.UIThread becomes the UI thread (Avalonia 12.1.3,
// Dispatcher.ThreadStorage.cs ResetGlobalState and the Dispatcher constructor). The suite runs
// four collections at once and the app posts to Dispatcher.UIThread from background threads,
// so now and then one of those threads took the UI thread in that gap, and the session's own
// setup then failed in DefaultRenderLoop.Add with "The calling thread cannot access this object
// because a different thread owns it". It failed the v1.10.26.9 tag run on 30 September 2026
// (TDV2200ScreenshotTests.Screenshot_HiddenAttribute, a test that had passed everywhere else).
// A real running RetroTerm never resets its UI dispatcher, so PerAssembly is also the model
// that matches the app. UiDispatcherIsolationTests pins this.
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Provides Avalonia application builder for headless testing
/// </summary>
public class AvaloniaTestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<TestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false // Required for screenshot capture
            })
            .LogToTrace();
    }
}

/// <summary>
/// Minimal Avalonia application for headless testing.
///
/// Loads FluentTheme so controls get REAL templates — without it, template-part
/// style selectors are never evaluated and window smoke tests can't catch
/// selector bugs (a bad selector crashed the script editor on open, 2026-08-05,
/// while the un-themed headless test passed).
///
/// It ALSO loads RetroTerm's own DarkTheme.axaml and applies a theme through
/// ThemeManager, in the same order App.axaml does. Until 2026-08-28 it did neither,
/// so every headless test rendered the app WITHOUT its own stylesheet and without
/// any of the ThemeManager brushes: no RetroTerm style and no theme colour had ever
/// been exercised by the suite, and a style that silently failed to apply looked
/// exactly like one that worked. Found while moving the window chrome onto the
/// shared style layer — the chrome tests reported Avalonia's stock 14px font
/// because the stylesheet setting 12px was not loaded at all.
/// </summary>
public class TestApp : Application
{
    /// <summary>
    /// The run's own preferences file (MCP off), which ThemeManager reads and writes in the
    /// tests instead of the user's real one. A test that points ThemeManager.PreferencesPathForTesting
    /// at a file of its own puts this back afterwards.
    /// </summary>
    public static string PreferencesFile { get; private set; } = string.Empty;

    /// <summary>
    /// Builds the same style stack the real application uses: Fluent first for the
    /// control templates, then RetroTerm's own styles on top, then a theme so every
    /// DynamicResource brush resolves.
    /// </summary>
    public override void Initialize()
    {
        // The preferences of the run's own, loaded first. Until 2 December 2026 the test app had
        // none: ThemeManager kept its built-in defaults (it reads a file only in Initialize, which
        // the test app does not call), so MCP was on at 5715 and every MainWindow a test made
        // started the MCP server on the user's real port. It failed while the user's RetroTerm had
        // the port, and a red "address already in use" strip showed in the pictures; with RetroTerm
        // closed, a test window would have taken the port. And a test that saved preferences
        // without a path of its own wrote the user's real file. MCP is off here; McpEndToEndTests
        // starts a server of its own on a port of its own. A test that points the path elsewhere
        // puts back PreferencesFile, never null (null is the user's real file).
        PreferencesFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
            "RetroTermTestPreferences-" + System.Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".txt");
        System.IO.File.WriteAllText(PreferencesFile, "mcp-enabled=False" + System.Environment.NewLine);
        System.AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                System.IO.File.Delete(PreferencesFile);
            }
            catch (System.IO.IOException)
            {
                // Still open at exit: it is in %TEMP% and named by the run, and the next run with
                // the same process id overwrites it.
            }
        };
        RetroTerm.Desktop.Themes.ThemeManager.PreferencesPathForTesting = PreferencesFile;
        RetroTerm.Desktop.Themes.ThemeManager.Instance.LoadPreferencesForTesting();

        // A test window closed while a tab is still connected answers "Close all N active
        // connections?" with Close All, so it really closes (BUGS.md B46, 3 December 2026: 36 of
        // 44 such questions in a run were never answered and stayed open). The tests of the
        // question itself set this to null for their own run.
        RetroTerm.Desktop.MainWindow.CloseQuestionAnswerForTesting = _ => System.Threading.Tasks.Task.FromResult(true);

        Styles.Add(new global::Avalonia.Themes.Fluent.FluentTheme());
        // The dock's styles, in App.axaml's place: after Fluent, before RetroTerm's own. Loaded
        // before any control is attached, or a docked tool draws nothing and its test proves nothing.
        Styles.Add(new global::Dock.Avalonia.Themes.Fluent.DockFluentTheme());
        // Load the app assembly (RetroTerm.Desktop.dll) before anything asks for an avares://RetroTerm.Desktop/
        // address. In the real app it is the program itself, so it is always loaded; in a test
        // run it is only loaded once some test has touched one of its types. Measured
        // 23 November 2026, after the assembly was renamed from RetroTerm.Desktop to RetroTerm:
        // run on their own, the WindowIcon and HostFiles tests failed with "No precompiled XAML
        // found for avares://RetroTerm/Styles/FluentTheme.axaml", and passed with this line. Why
        // the old name was found without it is not known. Since 1 January 2027 the assembly is
        // RetroTerm.Desktop again (the naming rule), and the line stays: it costs nothing.
        System.GC.KeepAlive(typeof(RetroTerm.Desktop.App).Assembly);
        // RetroFrame's shared styles, between Fluent and RetroTerm's own, as in App.axaml.
        Styles.Add(new StyleInclude(new System.Uri("avares://RetroFrame.Avalonia/Styles/"))
        {
            Source = new System.Uri("avares://RetroFrame.Avalonia/Styles/RetroFrame.axaml")
        });
        // BOTH of RetroTerm's stylesheets, in App.axaml's order. Until 27 September 2026 only
        // DarkTheme.axaml was loaded here, so every class defined in the app's own
        // FluentTheme.axaml - dialog-primary, dialog-secondary, dialog-danger, fluent-button,
        // fkey, the dialog footer - was invisible to every headless test: a button carrying
        // one of them rendered as a stock grey Fluent button and nothing went red. Found when a
        // test asserting the Close RetroTerm dialog's Close All button is red read back grey.
        Styles.Add(new StyleInclude(new System.Uri("avares://RetroTerm.Desktop/Styles/"))
        {
            Source = new System.Uri("avares://RetroTerm.Desktop/Styles/FluentTheme.axaml")
        });
        Styles.Add(new StyleInclude(new System.Uri("avares://RetroTerm.Desktop/Styles/"))
        {
            Source = new System.Uri("avares://RetroTerm.Desktop/Styles/DarkTheme.axaml")
        });
    }

    /// <summary>
    /// Applies the default theme once the framework is up, which is what fills
    /// Application.Resources with the WindowBackgroundBrush / PrimaryTextBrush family.
    /// </summary>
    public override void OnFrameworkInitializationCompleted()
    {


        // persist:false — Initialize() and a plain ApplyTheme() both write the user's real
        // preferences file, and a test run must never touch it.
        RetroTerm.Desktop.Themes.ThemeManager.Instance.ApplyTheme(
            RetroTerm.Desktop.Themes.BuiltInThemes.Dark, persist: false);

        // The installed fonts, as the app has them, but with a fonts folder of the run's own under
        // %TEMP% (made only if a test loads a font file into it), never the user's real one.
        RetroTerm.Core.Configuration.TerminalFontChoices.Catalogue = new RetroTerm.Desktop.Fonts.InstalledFonts(
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTestFonts-" + System.Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        // The saved connections (the side panel lists them) from a file of the run's own under
        // %TEMP%, never the user's real one: until 2 December 2026 every MainWindow a test made
        // read the real host-configurations.json, and its connection names showed in the pictures.
        // The file does not exist until a test saves a connection into it.
        RetroTerm.Desktop.MainWindow.ConfigPathForTesting = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
            "RetroTermTestConnections-" + System.Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json");
        base.OnFrameworkInitializationCompleted();
    }
}
