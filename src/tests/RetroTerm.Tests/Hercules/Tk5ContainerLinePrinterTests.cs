//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Hercules
{
    /// <summary>
    /// The line printer against a real Hercules: a TK5 container of the test's own, its printer 00E
    /// made a sockdev printer, one job submitted through its card reader, and the printout received
    /// by RetroTerm's own <see cref="Core.Protocols.Net.LinePrinterConnection"/> and
    /// <see cref="LinePrinterEmulator"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Never the developer's own TK5: the test starts <c>ghcr.io/mvslovers/tk5:latest</c> under a
    /// name of its own, publishes only two ports on 127.0.0.1 (22121 for the printer socket, 28080
    /// for the card reader; the ports docs\spec\IBM3270\MVSMF.md set aside for the test
    /// container), and removes the container afterwards. Its printer is changed with the Hercules
    /// command <c>devinit 000E 1403 sockdev</c>, written to the container's Hercules command input
    /// (/tmp/hercules.stdin, see the image's entrypoint.sh); no configuration file is edited.
    /// </para>
    /// <para>
    /// Needs Docker and the image. Outside the routine gate (Category Hercules), and FAILS when
    /// Docker or a port is not there, naming which.
    /// </para>
    /// </remarks>
    [Trait("Category", "Hercules")]
    [Collection("Hercules")]
    public class Tk5ContainerLinePrinterTests
    {
        private const int PrinterPort = 22121;
        private const int ReaderPort = 28080;
        private static readonly TimeSpan BootDeadline = TimeSpan.FromMinutes(4);
        private static readonly TimeSpan PrintDeadline = TimeSpan.FromMinutes(2);

        [Fact(Timeout = Tk5Scenario.TestTimeoutMs)]
        public async Task AJobPrintedOnTk5ArrivesAsOneJobOfSevenSheets()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            AssertPortFree(PrinterPort);
            AssertPortFree(ReaderPort);

            string name = "retroterm-lpr-test-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Docker("run -d --name " + name + " -p 127.0.0.1:" + PrinterPort + ":1403 -p 127.0.0.1:" + ReaderPort + ":3505 ghcr.io/mvslovers/tk5:latest");
            try
            {
                // JES2 has started its printers once PRINTER1 (device 00E, class A) is inactive.
                await WaitForLogAsync(name, "PRINTER1 INACTIVE", BootDeadline, token);
                Docker("exec " + name + " sh -c \"echo 'devinit 000E 1403 sockdev' > /tmp/hercules.stdin\"");
                await WaitForLogAsync(name, "000E COMM: device bound to socket 1403", TimeSpan.FromSeconds(30), token);

                var printer = new LinePrinterEmulator();
                var output = new CapturingOutput();
                printer.Configure(output, 3);
                var session = new TerminalSession(printer, "Test");
                IConnection connection = ConnectionFactory.CreateConnection(new ConnectionFactory.ConnectionParameters
                {
                    Protocol = ConnectionFactory.ProtocolType.LinePrinter,
                    Host = "127.0.0.1",
                    Port = PrinterPort,
                });
                await session.ConnectAsync(connection, token);
                await WaitForLogAsync(name, "connected to device 1403", TimeSpan.FromSeconds(30), token);

                Submit(
                    "//LPRTEST  JOB (1),'LINE PRINTER',CLASS=A,MSGCLASS=A,MSGLEVEL=(1,1)",
                    "//PRINT    EXEC PGM=IEBGENER",
                    "//SYSPRINT DD SYSOUT=A",
                    "//SYSIN    DD DUMMY",
                    "//SYSUT2   DD SYSOUT=A",
                    "//SYSUT1   DD *",
                    "FIRST LINE OF THE TEST PRINTOUT",
                    "SECOND LINE, ABC 123",
                    "/*",
                    "//");

                // The app's once-a-second check, driven here until the quiet time ends the job.
                DateTime end = DateTime.UtcNow + PrintDeadline;
                while (!output.Written.Task.IsCompleted)
                {
                    Assert.True(DateTime.UtcNow < end, "no job was written within " + PrintDeadline);
                    await session.RunOnSessionThreadAsync(() => printer.CheckQuietTime(DateTime.UtcNow));
                    await Task.Delay(250, token);
                }

                PrintJob job = await output.Written.Task;
                Assert.Equal(7, job.PageCount);
                Assert.Equal(new[] { "FIRST LINE OF THE TEST PRINTOUT", "SECOND LINE, ABC 123" }, job.Page(5));
                Assert.Equal("3 seconds with no data", Assert.Single(printer.Jobs).EndedBy);
                await session.DisconnectAsync();
            }
            finally
            {
                Docker("rm -f " + name);
            }
        }

        private static void AssertPortFree(int port)
        {
            IPEndPoint[] listening = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
            for (int i = 0; i < listening.Length; i++)
            {
                Assert.False(listening[i].Port == port, "port " + port + " is already in use; the test container needs it");
            }
        }

        private static void Submit(params string[] cards)
        {
            using var reader = new TcpClient();
            reader.Connect(IPAddress.Loopback, ReaderPort);
            byte[] deck = Encoding.ASCII.GetBytes(string.Join("\n", cards) + "\n");
            reader.GetStream().Write(deck, 0, deck.Length);
        }

        // Polls the container's Hercules log for a text, with a deadline. Never a fixed sleep.
        private static async Task WaitForLogAsync(string name, string text, TimeSpan deadline, CancellationToken token)
        {
            DateTime end = DateTime.UtcNow + deadline;
            while (true)
            {
                string log = Docker("exec " + name + " cat /tk5/log/3033.log", allowFailure: true);
                if (log.Contains(text, StringComparison.Ordinal))
                {
                    return;
                }

                Assert.True(DateTime.UtcNow < end, "'" + text + "' did not appear in the container's Hercules log within " + deadline);
                await Task.Delay(1000, token);
            }
        }

        private static string Docker(string arguments, bool allowFailure = false)
        {
            var start = new ProcessStartInfo("docker", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using Process process = Process.Start(start) ?? throw new InvalidOperationException("docker could not be started");
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            if (process.ExitCode != 0 && !allowFailure)
            {
                throw new InvalidOperationException("docker " + arguments + " failed: " + stderr.Result);
            }

            return stdout.Result;
        }

        private sealed class CapturingOutput : IPrintJobOutput
        {
            public TaskCompletionSource<PrintJob> Written { get; } = new TaskCompletionSource<PrintJob>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string Description => "a test";

            public string Write(PrintJob job, int number, DateTime localTime)
            {
                Written.TrySetResult(job);
                return "job " + number;
            }
        }
    }
}
