//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Printing;

using Xunit;

namespace RetroTerm.Tests.Terminal.Printing;

/// <summary>
/// The listing behind View, Printed Files (Core, PrintedFileList) and the RetroTerm print folder
/// (PrintJobFiles.DefaultFolder, set from Preferences), 1 December 2026. Serialised with the UI
/// tests because the print folder is one value for the whole program.
/// </summary>
[Collection("Avalonia")]
public sealed class PrintedFileListTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTerm.Tests.PrintedFileList." + Guid.NewGuid().ToString("N"));
    private readonly string? _globalBefore = PrintJobFiles.GlobalFolder;

    public PrintedFileListTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        PrintJobFiles.GlobalFolder = _globalBefore;
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData("TK5-2026-11-30-1712-screen.pdf", PrintedFileKind.Screen)]
    [InlineData("TK5-2026-11-30-1712-job.pdf", PrintedFileKind.Job)]
    [InlineData("TK5-2026-11-30-1712-job-incomplete.pdf", PrintedFileKind.Incomplete)]
    [InlineData("TK5-2026-11-30-1712-screen-incomplete.pdf", PrintedFileKind.Incomplete)]
    [InlineData("TK5-2026-11-30-1712-job_3.pdf", PrintedFileKind.Job)]
    [InlineData("my_host-2026-11-30-1712-job-incomplete_2.pdf", PrintedFileKind.Incomplete)]
    [InlineData("print-20261123-164001-001.pdf", PrintedFileKind.Other)]
    [InlineData("TK5-2026-11-30-1712-other.pdf", PrintedFileKind.Other)]
    [InlineData("notes.pdf", PrintedFileKind.Other)]
    public void TheKindIsReadFromTheName(string name, PrintedFileKind kind)
    {
        Assert.Equal(kind, PrintedFileList.KindOf(name));
    }

    [Fact]
    public void TheMinuteIsReadFromTheName()
    {
        Assert.Equal(new DateTime(2026, 11, 30, 17, 12, 0), PrintedFileList.TimeOf("TK5-2026-11-30-1712-job.pdf"));
        Assert.Null(PrintedFileList.TimeOf("notes.pdf"));

        // The right shape but not a real date.
        Assert.Null(PrintedFileList.TimeOf("TK5-2026-13-45-9999-job.pdf"));
    }

    [Fact]
    public void PagesAreCountedInThePdf()
    {
        string pdf = Path.Combine(_folder, "a.pdf");
        File.WriteAllText(pdf, "%PDF-1.4\n<< /Type /Pages /Count 3 >>\n<< /Type /Page >>\n<< /Type/Page >>\n<< /Type\n/Page /Parent 1 0 R >>");
        Assert.Equal(3, PrintedFileList.CountPdfPages(pdf));

        File.WriteAllText(pdf, "%PDF-1.4 and no pages");
        Assert.Null(PrintedFileList.CountPdfPages(pdf));

        File.WriteAllText(pdf, "not a pdf /Type /Page");
        Assert.Null(PrintedFileList.CountPdfPages(pdf));

        Assert.Null(PrintedFileList.CountPdfPages(Path.Combine(_folder, "missing.pdf")));
    }

    [Fact]
    public void TheFilterMatchesHostNameAndKindAndTheHostChoice()
    {
        var job = new PrintedFile(Path.Combine(_folder, "TK5-2026-11-30-1712-job.pdf"), "TK5", DateTime.Now, 10, PrintedFileKind.Job);
        Assert.True(PrintedFileList.Matches(job, null, null));
        Assert.True(PrintedFileList.Matches(job, "  ", null));
        Assert.True(PrintedFileList.Matches(job, "tk5", null));
        Assert.True(PrintedFileList.Matches(job, "1712", null));
        Assert.True(PrintedFileList.Matches(job, "JOB", null));
        Assert.False(PrintedFileList.Matches(job, "screen", null));
        Assert.True(PrintedFileList.Matches(job, null, "tk5"));
        Assert.False(PrintedFileList.Matches(job, null, "unix"));
    }

    [Fact]
    public void ThePrintFolderIsTheStandardOneUntilPreferencesSetsOne()
    {
        PrintJobFiles.GlobalFolder = null;
        string standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RetroTerm", "Printer");
        Assert.Equal(standard, PrintJobFiles.StandardFolder);
        Assert.Equal(standard, PrintJobFiles.DefaultFolder);

        PrintJobFiles.GlobalFolder = "   ";
        Assert.Equal(standard, PrintJobFiles.DefaultFolder);

        PrintJobFiles.GlobalFolder = _folder;
        Assert.Equal(_folder, PrintJobFiles.DefaultFolder);
        Assert.Equal("the RetroTerm print folder (" + _folder + ")", PrintJobFiles.DefaultFolderWords);
    }

    [Fact]
    public void APrintWithNoFolderGoesToThePrintFolderAndAConnectionFolderStillWins()
    {
        PrintJobFiles.GlobalFolder = _folder;
        var job = new PrintJob(new System.Collections.Generic.List<System.Collections.Generic.List<string>> { new System.Collections.Generic.List<string> { "LINE" } }, 4);
        string written = new TextPrintJobOutput(null, "TK5").Write(job, 1, new DateTime(2026, 12, 1, 9, 0, 0));
        Assert.Equal(_folder, Path.GetDirectoryName(written));
        Assert.Equal("text files in " + _folder, new TextPrintJobOutput(null).Description);

        string own = Path.Combine(_folder, "own");
        string ownWritten = new TextPrintJobOutput(own, "TK5").Write(job, 2, new DateTime(2026, 12, 1, 9, 0, 0));
        Assert.Equal(own, Path.GetDirectoryName(ownWritten));
    }

    [Fact]
    public void ConnShowNamesThePrintFolder()
    {
        PrintJobFiles.GlobalFolder = _folder;
        var config = new HostConfiguration { Name = "printer", Protocol = "TN3270", EmulatorType = "IBM-3287-1" };
        var shown = new System.Text.StringBuilder();
        Ibm3270ConnectionSettings.Describe(config, shown);
        Assert.Contains("printer folder: the RetroTerm print folder (" + _folder + ")\n", shown.ToString(), StringComparison.Ordinal);
    }
}
