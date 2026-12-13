//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using RetroTerm.Core.Terminal.Printing;

using Xunit;

namespace RetroTerm.Tests.Printing;

/// <summary>
/// The job log (Ronny, 13 December 2026): one line per finished job in print-jobs.log in the
/// printer's folder, read back for the Job log page.
/// </summary>
public class PrinterJobLogTests
{
    [Fact]
    public void JobsAreAppendedAndReadBackInOrderWithTabsAndBreaksFlattened()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroTermJobLog-" + Guid.NewGuid().ToString("N"));
        try
        {
            var first = new PrinterJobRecord(1, new DateTime(2026, 12, 13, 10, 0, 5), 7, "5 seconds with no data", false, folder + "\\job1.pdf");
            var second = new PrinterJobRecord(2, new DateTime(2026, 12, 13, 10, 1, 0), 1, "end of job\tfrom host", true, "disk full\r\nreally");
            PrinterJobLog.Append(folder, "TK5 1403", first);
            PrinterJobLog.Append(folder, "TK5 1403", second);
            File.AppendAllText(Path.Combine(folder, PrinterJobLog.FileName), "not a job line\n");

            List<PrinterJobLogLine> lines = PrinterJobLog.Read(folder);
            Assert.Equal(2, lines.Count);
            Assert.Equal("TK5 1403", lines[0].Printer);
            Assert.Equal(7, lines[0].Job.Pages);
            Assert.False(lines[0].Job.Failed);
            Assert.Equal(first.LocalTime, lines[0].Job.LocalTime);
            Assert.True(lines[1].Job.Failed);
            Assert.Equal("end of job from host", lines[1].Job.EndedBy);
            Assert.Equal("disk full  really", lines[1].Job.Result);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void NoLogFileIsNoLinesAndTheFolderFollowsTheConnection()
    {
        string folder = Path.Combine(Path.GetTempPath(), "RetroTermJobLog-" + Guid.NewGuid().ToString("N"));
        Assert.Empty(PrinterJobLog.Read(folder));
        Assert.Equal(folder, PrinterJobLog.FolderFor(" " + folder + " "));
        Assert.Equal(PrintJobFiles.DefaultFolder, PrinterJobLog.FolderFor(null));
    }
}
