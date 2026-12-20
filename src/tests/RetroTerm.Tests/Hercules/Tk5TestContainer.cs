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
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Tests.Hercules
{
    /// <summary>
    /// The TK5 test container the live TK5 tests run against: started by the tests themselves, once
    /// per test run, and removed when the test process ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Image <c>ghcr.io/mvslovers/tk5:latest</c>, container name <c>retroterm-tk5-test</c>, and only
    /// two ports, both on 127.0.0.1: 23270 for the terminals (inside 3270) and 23505 for the socket
    /// card reader (inside 3505, device 000C in the image's conf/tk5.cnf). Never host port 3270,
    /// which is the developer's own TK5 (Ronny, 1 December 2026: the tests must never reach it).
    /// 23270 is the port docs\spec\IBM3270\MVSMF.md sets aside for terminals on the test container;
    /// RetroIO's live tests use the same one, so the two suites cannot run at the same time, and the
    /// start fails naming the port when it is taken.
    /// </para>
    /// <para>
    /// Ready is TSO's <c>IKT005I TCAS IS INITIALIZED</c> in the container's Hercules log
    /// (/tk5/log/3033.log): measured 1 December 2026, it came about ten seconds after
    /// <c>docker run</c>. Before that the 3270 port already accepts connections but there is no
    /// logon screen. The log is polled with a deadline; there is no fixed wait.
    /// </para>
    /// <para>
    /// After that, every VTAM terminal is woken once with Enter (<see cref="WakeTerminals"/>).
    /// Measured 1 December 2026 on a fresh container: VTAM activates the local 3270 nodes
    /// CUU0C0 to CUU0C6 (conf/tk5.cnf devices 00C0 to 00C6) while no client is connected, gets
    /// <c>IEA000I 0C0,IOE,05,0200,...,NET</c> (intervention required: Hercules has no terminal
    /// there), and from then on a client that connects sees Hercules' information panel for ever
    /// (40 s watched); <c>V NET,INACT</c> then <c>V NET,ACT</c> with nobody connected gives the
    /// same IOE again. One Enter from a connected client (NETSOL answers INPUT NOT RECOGNIZED)
    /// brings the node back, and every later connect gets the logon panel on its own, which is
    /// what the scenario steps expect (Tk5CommonSteps.AddLogon). So the test container is put in
    /// the state of a TK5 whose terminals have been used, before any test connects. The cause is
    /// in MVS/VTAM on the image, not in RetroTerm.
    /// </para>
    /// <para>
    /// Then JRP, TK5's printer program, is started (<see cref="StartJrp"/>; Ronny's decision,
    /// 2 December 2026). The image runs TK5's minimal start script, SYS1.PARMLIB(STARTMIN)
    /// (TK5_START_SCRIPT in the image's environment), which does not start JRP: <c>S JRP</c> alone
    /// ends with <c>JRPE100 ACB NOT AVAILIBLE</c> and ABEND U0005, because the VTAM major node
    /// AJRP is not active. TK5's full script STARTSTD activates AJRP with NET and then issues
    /// <c>S JRP</c>. Both measured on the image's hardcopy, 2 December 2026, and on a STARTMIN
    /// container <c>V NET,ACT,ID=AJRP</c> answers <c>IST093I AJRP ACTIVE</c> and <c>S JRP</c> then
    /// answers <c>JRPI101 INITIALIZATION COMPLETE</c> and <c>JRP904I - JRP WAITING FOR COMMAND.</c>
    /// Only those two commands are taken over, not the whole full script, so every other test sees
    /// the same minimal TK5 as before. The printer (device 00C7) connects on the terminal port,
    /// so no other port is published.
    /// </para>
    /// </remarks>
    internal static class Tk5TestContainer
    {
        /// <summary>
        /// The host the container's ports are published on.
        /// </summary>
        public const string Host = "127.0.0.1";

        /// <summary>
        /// The host port for the container's terminals. Never 3270.
        /// </summary>
        public const int TerminalPort = 23270;

        /// <summary>
        /// The host port for the container's socket card reader.
        /// </summary>
        public const int CardReaderPort = 23505;

        private const string Name = "retroterm-tk5-test";

        private const string Image = "ghcr.io/mvslovers/tk5:latest";

        // Long enough for docker run to pull the image the first time.
        private const int DockerDeadlineMs = 10 * 60 * 1000;

        private static readonly TimeSpan ReadyDeadline = TimeSpan.FromMinutes(3);

        private static readonly object Gate = new object();

        private static bool started;

        /// <summary>
        /// Starts the container if this test run has not yet done so, and returns when TSO accepts
        /// logons. Throws, naming the cause, when Docker, the image or a port is missing.
        /// </summary>
        public static void EnsureStarted()
        {
            lock (Gate)
            {
                if (started)
                {
                    return;
                }

                // A container of this name left by a killed earlier run would hold the ports.
                Docker("rm -f " + Name, allowFailure: true);
                AssertPortFree(TerminalPort);
                AssertPortFree(CardReaderPort);
                Docker("run -d --name " + Name +
                    " -p " + Host + ":" + TerminalPort + ":3270" +
                    " -p " + Host + ":" + CardReaderPort + ":3505 " + Image);
                started = true;
                AppDomain.CurrentDomain.ProcessExit += (sender, args) => Docker("rm -f " + Name, allowFailure: true);

                DateTime end = DateTime.UtcNow + ReadyDeadline;
                while (true)
                {
                    string log = Docker("exec " + Name + " cat /tk5/log/3033.log", allowFailure: true);
                    if (log.Contains("IKT005I TCAS IS INITIALIZED", StringComparison.Ordinal))
                    {
                        WakeTerminals(Host, TerminalPort, Tk5Settings.FindOnPath("s3270.exe"));
                        StartJrp();
                        return;
                    }

                    if (DateTime.UtcNow >= end)
                    {
                        throw new Xunit.Sdk.XunitException("The TK5 test container did not report IKT005I TCAS IS INITIALIZED within " + ReadyDeadline + ".");
                    }

                    Thread.Sleep(500);
                }
            }
        }

        /// <summary>
        /// The number of local VTAM 3270 terminals in the image's conf/tk5.cnf (00C0 to 00C6).
        /// </summary>
        private const int VtamTerminals = 7;

        // Connects one s3270 per VTAM terminal, all at the same time so that Hercules gives each
        // a different device, presses Enter on each and waits for the host's answer, then lets
        // them all go. See the class remarks for why. Also used, once per run, on the TK5 named in
        // tk5-tests.json (Tk5Settings): measured 20 December 2026, every test against Ronny's
        // running TK5 got Hercules' information panel instead of the logon panel, the same state
        // as a fresh container. Hercules only hands a client a FREE device, so a terminal session
        // already open on that TK5 is never reached.
        internal static void WakeTerminals(string host, int port, string s3270)
        {
            if (!System.IO.File.Exists(s3270))
            {
                throw new Xunit.Sdk.XunitException("Waking the TK5 VTAM terminals needs s3270.exe (" + s3270 + "), on the PATH or named in tk5-tests.json (see Tk5TestContainer).");
            }

            var clients = new Process[VtamTerminals];
            try
            {
                for (int i = 0; i < VtamTerminals; i++)
                {
                    var start = new ProcessStartInfo(s3270)
                    {
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                    };
                    clients[i] = Process.Start(start) ?? throw new Xunit.Sdk.XunitException("s3270 could not be started.");
                    Run(clients[i], "Connect(N:" + host + ":" + port + ")");
                    Run(clients[i], "Wait(60,Output)");
                }

                for (int i = 0; i < VtamTerminals; i++)
                {
                    Run(clients[i], "Enter()");
                    Run(clients[i], "Wait(60,Output)");
                }
            }
            finally
            {
                for (int i = 0; i < VtamTerminals; i++)
                {
                    if (clients[i] != null)
                    {
                        clients[i].StandardInput.WriteLine("Quit()");
                        clients[i].StandardInput.Close();
                        clients[i].WaitForExit(10000);
                        if (!clients[i].HasExited)
                        {
                            clients[i].Kill();
                        }

                        clients[i].Dispose();
                    }
                }
            }
        }

        // Starts JRP, TK5's printer program, the way TK5's full start script does. See the class
        // remarks for where each command and answer comes from.
        private static void StartJrp()
        {
            ConsoleCommand("V NET,ACT,ID=AJRP", "IST093I  AJRP     ACTIVE");
            ConsoleCommand("S JRP", "JRP904I - JRP WAITING FOR COMMAND.");
        }

        // Types one MVS console command (the '/' prefix hands it from Hercules to MVS) into
        // Hercules' stdin, the FIFO /tmp/hercules.stdin the image's /entrypoint.sh keeps open,
        // then waits, with a deadline, for the expected answer in the console hardcopy
        // (/tk5/log/hardcopy.log, device 030E), looking only at what was written after the
        // command was sent.
        private static void ConsoleCommand(string command, string answer)
        {
            int before = Docker("exec " + Name + " cat /tk5/log/hardcopy.log", allowFailure: true).Length;
            Docker("exec " + Name + " sh -c \"echo '/" + command + "' > /tmp/hercules.stdin\"");
            DateTime end = DateTime.UtcNow + ReadyDeadline;
            while (true)
            {
                string hardcopy = Docker("exec " + Name + " cat /tk5/log/hardcopy.log", allowFailure: true);
                if (hardcopy.Length > before && hardcopy.IndexOf(answer, before, StringComparison.Ordinal) >= 0)
                {
                    return;
                }

                if (DateTime.UtcNow >= end)
                {
                    throw new Xunit.Sdk.XunitException("The TK5 test container did not answer '" + command + "' with '" + answer + "' within " + ReadyDeadline + ". Its console hardcopy:\n" + hardcopy);
                }

                Thread.Sleep(500);
            }
        }

        // Sends one s3270 action and reads its reply up to the "ok" or "error" line.
        private static void Run(Process client, string action)
        {
            client.StandardInput.WriteLine(action);
            client.StandardInput.Flush();
            while (true)
            {
                string? line = client.StandardOutput.ReadLine();
                if (line == null)
                {
                    throw new Xunit.Sdk.XunitException("s3270 ended during '" + action + "' while waking the TK5 test container's terminals.");
                }

                if (line == "ok")
                {
                    return;
                }

                if (line == "error")
                {
                    throw new Xunit.Sdk.XunitException("s3270 refused '" + action + "' while waking the TK5 test container's terminals.");
                }
            }
        }

        private static void AssertPortFree(int port)
        {
            IPEndPoint[] listening = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
            for (int i = 0; i < listening.Length; i++)
            {
                if (listening[i].Port == port)
                {
                    throw new Xunit.Sdk.XunitException("Port " + port + " is already in use; the TK5 test container needs it (RetroIO's retroio-mvsmf-test uses 23270 too).");
                }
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
            using Process process = Process.Start(start) ?? throw new Xunit.Sdk.XunitException("docker could not be started; the TK5 tests need Docker.");
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();

            // Bounded: a docker command that never returns (Docker Desktop stopped half-way, an
            // image pull that stalls) must fail the run by name, never hold it for ever. The
            // container start runs from the test body, under each test's own Timeout too.
            if (!process.WaitForExit(DockerDeadlineMs))
            {
                // Ours: started just above, killed by its own handle, never by name.
                process.Kill(entireProcessTree: true);
                throw new Xunit.Sdk.XunitException("docker " + arguments + " did not finish within " + DockerDeadlineMs + " ms.");
            }

            if (process.ExitCode != 0 && !allowFailure)
            {
                throw new Xunit.Sdk.XunitException("docker " + arguments + " failed: " + stderr.Result);
            }

            return stdout.Result;
        }
    }
}
