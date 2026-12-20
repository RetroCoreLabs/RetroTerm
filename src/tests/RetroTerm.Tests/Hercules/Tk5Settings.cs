//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;

using System.Text.Json;

namespace RetroTerm.Tests.Hercules
{
    /// <summary>
    /// Where the live TK5 host is and who to log on as: the host named in
    /// %USERPROFILE%\.retroterm\tk5-tests.json when that file exists, otherwise the TK5 test
    /// container the tests start themselves (Tk5TestContainer: 127.0.0.1, terminal port 23270).
    /// </summary>
    /// <remarks>
    /// <para><b>Which host</b></para>
    /// From 1 December 2026 the file was not read and the tests only ever ran on the throwaway
    /// container, so they could never change the developer's own TK5. On 20 December 2026 Ronny
    /// chose to run them against the Hercules already running instead, knowing that the tests log
    /// on as the default users, create and delete data sets, upload files and submit jobs there.
    /// So the file wins when it exists; delete it to go back to the container.
    ///
    /// <para><b>Users</b></para>
    /// Without the file, the users are the published default users of a fresh TK5 image, written
    /// here as constants (not secret, Ronny, 1 December 2026); which of them log on to a fresh
    /// container was measured, see <see cref="DefaultUsers"/>. Two users so that each test has its
    /// own and a session one test leaves hanging never refuses the other's logon. The comparison
    /// tests log on as the compare user in BOTH terminals: another user has other data sets, and
    /// LISTCAT would differ for that alone. s3270.exe (for the s3270 comparisons) comes from the
    /// file, or is looked up on the PATH; a test that needs it fails naming it when it is not
    /// there, it never skips.
    /// </remarks>
    internal sealed class Tk5Settings
    {
        // The running TK5's terminals are woken once per test run (Tk5TestContainer.WakeTerminals).
        private static readonly object s_wakeLock = new object();

        private static bool s_woken;

        public string Host { get; private set; } = Tk5TestContainer.Host;

        public int Port { get; private set; } = Tk5TestContainer.TerminalPort;

        public string User { get; private set; } = string.Empty;

        public string Password { get; private set; } = string.Empty;

        public string CompareUser { get; private set; } = string.Empty;

        public string ComparePassword { get; private set; } = string.Empty;

        public string S3270 { get; private set; } = string.Empty;

        /// <summary>
        /// Gets the user that logs on to the JRP console (logon applid=cjrp) to start the 3287
        /// printer PRT4. Only users with read access to FACILITY JRPAUTH may: as shipped, HERC01
        /// and HERC02 (MVS TK4- Users Manual, "Operating JRP"). Empty when the file has none.
        /// </summary>
        public string JrpUser { get; private set; } = string.Empty;

        /// <summary>
        /// Gets the password of <see cref="JrpUser"/>.
        /// </summary>
        public string JrpPassword { get; private set; } = string.Empty;

        /// <summary>
        /// Gets the TCP port of TK5's socket card reader, or 0 when the file has none.
        /// </summary>
        public int CardReaderPort { get; private set; }

        /// <summary>
        /// The same settings logged on as the compare user.
        /// </summary>
        public Tk5Settings AsCompareUser()
        {
            return new Tk5Settings { Host = Host, Port = Port, User = CompareUser, Password = ComparePassword, S3270 = S3270 };
        }

        /// <summary>
        /// The same settings logged on as one of the <see cref="DefaultUsers"/>, for a test that
        /// can leave its TSO session behind on the host (BUGS.md B39: a stuck IND$FILE keeps the
        /// user logged on after the client has gone), so that no other test's logon is refused.
        /// </summary>
        /// <param name="index">
        /// The row in <see cref="DefaultUsers"/>.
        /// </param>
        /// <returns>
        /// The settings.
        /// </returns>
        public Tk5Settings AsDefaultUser(int index)
        {
            Tk5Settings copy = Through(Host, Port);
            copy.User = DefaultUsers[index, 0];
            copy.Password = DefaultUsers[index, 1];
            return copy;
        }

        /// <summary>
        /// The same settings pointed at another host and port: a relay that records the bytes
        /// (Tk5WireTap) in front of the real host.
        /// </summary>
        /// <param name="host">
        /// The host to connect to instead.
        /// </param>
        /// <param name="port">
        /// Its port.
        /// </param>
        /// <returns>
        /// The settings.
        /// </returns>
        public Tk5Settings Through(string host, int port)
        {
            return new Tk5Settings
            {
                Host = host,
                Port = port,
                User = User,
                Password = Password,
                CompareUser = CompareUser,
                ComparePassword = ComparePassword,
                S3270 = S3270,
                JrpUser = JrpUser,
                JrpPassword = JrpPassword,
                CardReaderPort = CardReaderPort,
            };
        }

        /// <summary>
        /// Every password in the settings file, for masking them out of what the tests print
        /// (Oracle\PasswordMask.cs). No file means none, so a machine without TK5 still masks by
        /// the non-display field rule alone.
        /// </summary>
        /// <returns>
        /// The passwords, empty ones left out.
        /// </returns>
        public static string[] Passwords()
        {
            int count = DefaultUsers.GetLength(0);
            Tk5Settings? fromFile = File.Exists(SettingsFilePath) ? LoadFromFile() : null;
            string[] found = new string[count + 3];
            for (int i = 0; i < count; i++)
            {
                found[i] = DefaultUsers[i, 1];
            }

            found[count] = fromFile?.Password ?? string.Empty;
            found[count + 1] = fromFile?.ComparePassword ?? string.Empty;
            found[count + 2] = fromFile?.JrpPassword ?? string.Empty;
            return found;
        }

        /// <summary>
        /// The published default users of a fresh TK5 image (user, password), public and not
        /// secret; used only against the test container. HERC01 and HERC02 are group ADMIN,
        /// HERC03 and HERC04 group USER (docs\spec\IBM3270\MVSMF.md).
        /// </summary>
        internal static readonly string[,] DefaultUsers =
        {
            { "HERC01", "CUL8TR" },
            { "HERC02", "CUL8TR" },
            { "HERC03", "PASS4U" },
            { "HERC04", "PASS4U" },
            { "IBMUSER", "IBMPASS" },
        };

        /// <summary>
        /// Gives the settings for the test container (started once per run): user HERC03, compare
        /// user HERC04, JRP user HERC01.
        /// </summary>
        /// <returns>
        /// The settings, pointed at the container.
        /// </returns>
        public static Tk5Settings Load()
        {
            Tk5Settings? fromFile = LoadFromFile();
            if (fromFile != null)
            {
                lock (s_wakeLock)
                {
                    if (!s_woken)
                    {
                        Tk5TestContainer.WakeTerminals(fromFile.Host, fromFile.Port, fromFile.S3270);
                        s_woken = true;
                    }
                }

                return fromFile;
            }

            var settings = new Tk5Settings
            {
                Host = Tk5TestContainer.Host,
                Port = Tk5TestContainer.TerminalPort,
                User = DefaultUsers[2, 0],
                Password = DefaultUsers[2, 1],
                CompareUser = DefaultUsers[3, 0],
                ComparePassword = DefaultUsers[3, 1],
                S3270 = FindOnPath("s3270.exe"),
                JrpUser = DefaultUsers[0, 0],
                JrpPassword = DefaultUsers[0, 1],
                CardReaderPort = Tk5TestContainer.CardReaderPort,
            };

            Tk5TestContainer.EnsureStarted();
            return settings;
        }

        /// <summary>
        /// The path of the settings file that points the tests at a running TK5.
        /// </summary>
        internal static string SettingsFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".retroterm", "tk5-tests.json");

        /// <summary>
        /// Reads the settings file, or gives null when there is none.
        /// </summary>
        /// <returns>
        /// The settings from the file, or null.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the file exists but lacks the host, the port, the user or the password, so a
        /// broken file fails the test naming the field instead of falling back to the container.
        /// </exception>
        private static Tk5Settings? LoadFromFile()
        {
            string path = SettingsFilePath;
            if (!File.Exists(path))
            {
                return null;
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = document.RootElement;
            var settings = new Tk5Settings
            {
                Host = Required(root, "host", path),
                Port = root.TryGetProperty("port", out JsonElement port) ? port.GetInt32() : throw Missing("port", path),
                User = Required(root, "user", path),
                Password = Required(root, "password", path),
                CompareUser = Optional(root, "compareUser"),
                ComparePassword = Optional(root, "comparePassword"),
                S3270 = Optional(root, "s3270"),
                JrpUser = Optional(root, "jrpUser"),
                JrpPassword = Optional(root, "jrpPassword"),
                CardReaderPort = root.TryGetProperty("cardReaderPort", out JsonElement reader) ? reader.GetInt32() : 0,
            };

            if (settings.S3270.Length == 0)
            {
                settings.S3270 = FindOnPath("s3270.exe");
            }

            return settings;
        }

        private static string Required(JsonElement root, string name, string path)
        {
            string value = Optional(root, name);
            return value.Length > 0 ? value : throw Missing(name, path);
        }

        private static string Optional(JsonElement root, string name)
        {
            return root.TryGetProperty(name, out JsonElement value) ? value.GetString() ?? string.Empty : string.Empty;
        }

        private static InvalidOperationException Missing(string name, string path)
        {
            return new InvalidOperationException($"{path} has no \"{name}\"");
        }

        internal static string FindOnPath(string file)
        {
            string[] folders = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator);
            for (int i = 0; i < folders.Length; i++)
            {
                if (folders[i].Length > 0 && File.Exists(Path.Combine(folders[i], file)))
                {
                    return Path.Combine(folders[i], file);
                }
            }

            return file;
        }
    }
}
