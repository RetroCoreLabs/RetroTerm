//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Core.Protocols;

/// <summary>
/// Implicit TLS for an outgoing connection: the connection is TLS from its first byte, as telnet
/// over TLS on port 992 is (Ronny's decision, 30 November 2026). The one place RetroTerm turns a
/// connected socket into a TLS stream, so the telnet connection and the TN3270 connection (display,
/// TN3270E and the 3287 printer) all check certificates by the same rule and refuse them with the
/// same words.
/// </summary>
/// <remarks>
/// <para>
/// TLS sits below telnet: every telnet byte, the option negotiation included, goes inside it. The
/// telnet STARTTLS option (a plain connection that turns into TLS after negotiating it, telnet
/// option 46, draft-altman-telnet-starttls-02) is <see cref="StartTlsAsync"/>: it agrees the
/// switch in plain telnet and then hands the same socket to <see cref="AuthenticateAsync"/>, so
/// both kinds check the certificate by the one rule.
/// </para>
/// <para>
/// The certificate is checked by .NET's SslStream against the computer's trusted authorities and
/// against the host name as it was typed. A refused certificate fails the connect with a message
/// that says why in plain words and gives the certificate's SHA-256 fingerprint, so a person can
/// compare it with what the host's owner says it should be before choosing to accept it.
/// </para>
/// </remarks>
public static class TlsTransport
{
    /// <summary>
    /// Runs the TLS handshake on a connected socket and returns the stream to read and write.
    /// </summary>
    /// <param name="socket">
    /// The connected socket. The returned stream owns it; on a failure it is closed here.
    /// </param>
    /// <param name="host">
    /// The host name as the user gave it: sent as the server name (SNI) and checked against the
    /// certificate.
    /// </param>
    /// <param name="port">
    /// The port, for the messages only.
    /// </param>
    /// <param name="acceptInvalidCertificate">
    /// True to go on with a certificate that fails the check (self-signed, expired, another name,
    /// an authority this computer does not trust). The session info then says why it failed.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the handshake; the socket is closed.
    /// </param>
    /// <returns>
    /// The TLS stream and what was agreed.
    /// </returns>
    /// <exception cref="TlsConnectException">
    /// The certificate was refused, or the handshake failed. The message says which, and why.
    /// </exception>
    public static async Task<(Stream Stream, TlsSessionInfo Info)> AuthenticateAsync(Socket socket, string host, int port,
        bool acceptInvalidCertificate, CancellationToken cancellationToken)
    {
        if (socket == null) throw new ArgumentNullException(nameof(socket));
        if (host == null) throw new ArgumentNullException(nameof(host));

        string where = host + ":" + port.ToString(CultureInfo.InvariantCulture);

        // What the check saw, kept by the callback for the message or the session info.
        X509Certificate2? seen = null;
        string? problem = null;

        bool Check(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
        {
            if (certificate != null)
            {
                seen = new X509Certificate2(certificate);
            }

            if (errors == SslPolicyErrors.None)
            {
                return true;
            }

            problem = Explain(errors, chain, seen, host);
            return acceptInvalidCertificate;
        }

        var network = new NetworkStream(socket, ownsSocket: true);
        var ssl = new SslStream(network, leaveInnerStreamOpen: false, Check);
        var options = new SslClientAuthenticationOptions
        {
            TargetHost = host,

            // None: the operating system picks the versions it allows (TLS 1.2 and 1.3 on a
            // current Windows), rather than RetroTerm pinning a list that goes out of date.
            EnabledSslProtocols = SslProtocols.None,
            CertificateRevocationCheckMode = X509RevocationMode.NoCheck,
        };

        try
        {
            await ssl.AuthenticateAsClientAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is AuthenticationException || e is IOException)
        {
            ssl.Dispose();
            if (problem != null && seen != null)
            {
                throw new TlsConnectException(RefusedMessage(where, problem, seen), e);
            }

            throw new TlsConnectException("TLS to " + where + " failed: " + e.Message
                + " (is the host speaking TLS on this port? A telnet port such as 23 or 3270 normally is not)", e);
        }
        catch
        {
            ssl.Dispose();
            throw;
        }

        var info = new TlsSessionInfo(
            ProtocolName(ssl.SslProtocol),
            seen?.Subject ?? string.Empty,
            seen?.Issuer ?? string.Empty,
            seen == null ? string.Empty : Fingerprint(seen),
            seen?.NotAfter,
            verified: problem == null,
            problem);
        return (ssl, info);
    }

    /// <summary>
    /// The telnet option number of START_TLS (draft-altman-telnet-starttls-02 section 2).
    /// </summary>
    public const byte StartTlsOption = 46;

    /// <summary>
    /// The START_TLS sub-command FOLLOWS (draft-altman-telnet-starttls-02 section 2).
    /// </summary>
    public const byte StartTlsFollows = 1;

    /// <summary>
    /// How long the host has to answer the request for STARTTLS before the connect fails.
    /// </summary>
    public static readonly TimeSpan StartTlsAnswerTime = TimeSpan.FromSeconds(15);

    // Telnet command bytes (RFC 854), for the STARTTLS exchange only.
    private const byte Iac = 255;
    private const byte Dont = 254;
    private const byte Do = 253;
    private const byte Wont = 252;
    private const byte Will = 251;
    private const byte Sb = 250;
    private const byte Se = 240;

    /// <summary>
    /// Telnet STARTTLS (telnet option 46, draft-altman-telnet-starttls-02): agrees with the host,
    /// in plain telnet on a connected socket, to switch to TLS, then runs the TLS handshake on the
    /// same socket with the same certificate check as <see cref="AuthenticateAsync"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The exchange, by the draft's roles (section 3): the server sends DO START_TLS and the client
    /// WILL START_TLS. RetroTerm is the client and sends IAC WILL START_TLS at once rather than
    /// waiting, which telnet allows (RFC 854); a host that sent DO first finds it as the answer.
    /// Once the host's DO and RetroTerm's WILL have both been seen, RetroTerm sends
    /// IAC SB START_TLS FOLLOWS IAC SE (section 3.1 step 2) and waits for the host's own FOLLOWS.
    /// After that FOLLOWS the next byte on the wire must be TLS (section 3), and RetroTerm sends
    /// the ClientHello (section 7.1 shows the client starting the handshake).
    /// </para>
    /// <para>
    /// Bytes are read one at a time, so not a single byte after the host's FOLLOWS is taken from
    /// the socket here: that byte belongs to TLS. Nothing else is written while this runs, because
    /// the connection calls it before its receive loop starts and before it reports Connected.
    /// </para>
    /// <para>
    /// Other telnet options the host asks for before FOLLOWS are refused (WONT / DONT): section
    /// 3.1 item 6 resets every option to WONT/DONT once TLS starts, and the real negotiation runs
    /// inside TLS afterwards "as if a new connection had just been established". After RetroTerm's
    /// FOLLOWS nothing is answered at all (section 3: the sender of FOLLOWS "MUST NOT respond to
    /// nor initiate any additional telnet commands"). Plain data from the host before TLS (a
    /// banner) is dropped: it is not protected, and the screen starts inside TLS.
    /// </para>
    /// <para>
    /// A host that refuses (DONT START_TLS) fails the connect. RetroTerm does not go on in plain
    /// text on its own: the user asked for TLS. Section 3.2 says a client whose TLS failed may
    /// reconnect without START_TLS; that is the user's choice (tls=off), never a silent one.
    /// </para>
    /// </remarks>
    /// <param name="socket">
    /// The connected socket. The returned stream owns it; on a failure it is closed here.
    /// </param>
    /// <param name="host">
    /// The host name as the user gave it, as for <see cref="AuthenticateAsync"/>.
    /// </param>
    /// <param name="port">
    /// The port, for the messages only.
    /// </param>
    /// <param name="acceptInvalidCertificate">
    /// True to go on with a certificate that fails the check.
    /// </param>
    /// <param name="answerTime">
    /// How long the host has to finish the exchange (its FOLLOWS); <see cref="StartTlsAnswerTime"/>
    /// normally.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the exchange or the handshake; the socket is closed.
    /// </param>
    /// <returns>
    /// The TLS stream and what was agreed.
    /// </returns>
    /// <exception cref="TlsConnectException">
    /// The host refused STARTTLS, did not answer in time, closed the connection, or the TLS
    /// handshake or certificate check failed. The message says which.
    /// </exception>
    public static async Task<(Stream Stream, TlsSessionInfo Info)> StartTlsAsync(Socket socket, string host, int port,
        bool acceptInvalidCertificate, TimeSpan answerTime, CancellationToken cancellationToken)
    {
        if (socket == null) throw new ArgumentNullException(nameof(socket));
        if (host == null) throw new ArgumentNullException(nameof(host));

        string where = host + ":" + port.ToString(CultureInfo.InvariantCulture);
        try
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                timeout.CancelAfter(answerTime);
                try
                {
                    await NegotiateStartTlsAsync(socket, where, timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TlsConnectException("The host at " + where + " did not finish agreeing to STARTTLS within "
                        + ((int)answerTime.TotalSeconds).ToString(CultureInfo.InvariantCulture)
                        + " seconds; RetroTerm does not go on without TLS (set tls=off for a plain connection)", null);
                }
            }
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        // The same handshake and check as implicit TLS; it closes the socket on a failure.
        return await AuthenticateAsync(socket, host, port, acceptInvalidCertificate, cancellationToken).ConfigureAwait(false);
    }

    // The plain-telnet half of STARTTLS: WILL, the host's DO, both FOLLOWS. Returns when the
    // host's FOLLOWS has been read; the next byte on the socket is the host's TLS.
    private static async Task NegotiateStartTlsAsync(Socket socket, string where, CancellationToken cancellationToken)
    {
        // ownsSocket false: the TLS stream takes the socket over afterwards.
        using var plain = new NetworkStream(socket, ownsSocket: false);
        await plain.WriteAsync(new byte[] { Iac, Will, StartTlsOption }, cancellationToken).ConfigureAwait(false);
        await plain.FlushAsync(cancellationToken).ConfigureAwait(false);

        bool sentFollows = false;
        byte[] one = new byte[1];

        // The subnegotiation being read: its option, its first data byte, how many data bytes.
        int sbOption = -1;
        int sbFirst = -1;

        // 0 data, 1 after IAC, 2 after IAC WILL/WONT/DO/DONT, 3 inside SB, 4 inside SB after IAC.
        int state = 0;
        byte verb = 0;
        while (true)
        {
            int read = await plain.ReadAsync(one, 0, 1, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new TlsConnectException("The host at " + where + " closed the connection while agreeing to STARTTLS", null);
            }

            byte b = one[0];
            switch (state)
            {
                case 0:
                    // Plain data before TLS (a banner) is dropped; see the remarks.
                    if (b == Iac) state = 1;
                    break;

                case 1:
                    if (b == Will || b == Wont || b == Do || b == Dont)
                    {
                        verb = b;
                        state = 2;
                    }
                    else if (b == Sb)
                    {
                        sbOption = -1;
                        sbFirst = -1;
                        state = 3;
                    }
                    else
                    {
                        // IAC IAC (a data 255), NOP, GA and the other two-byte commands.
                        state = 0;
                    }

                    break;

                case 2:
                    state = 0;
                    if (b == StartTlsOption)
                    {
                        if (verb == Dont)
                        {
                            throw new TlsConnectException("The host at " + where + " refused STARTTLS (it answered DONT START_TLS); "
                                + "RetroTerm does not go on without TLS. Set tls=off for a plain connection, or tls=on if the host has a separate TLS port", null);
                        }

                        if (verb == Do && !sentFollows)
                        {
                            // Section 3.1 step 2: WILL sent and DO received, so FOLLOWS at once.
                            await plain.WriteAsync(new byte[] { Iac, Sb, StartTlsOption, StartTlsFollows, Iac, Se }, cancellationToken).ConfigureAwait(false);
                            await plain.FlushAsync(cancellationToken).ConfigureAwait(false);
                            sentFollows = true;
                        }
                        else if (verb == Will && !sentFollows)
                        {
                            // Section 3: the server MUST NOT send WILL; the client refuses it.
                            await plain.WriteAsync(new byte[] { Iac, Dont, StartTlsOption }, cancellationToken).ConfigureAwait(false);
                            await plain.FlushAsync(cancellationToken).ConfigureAwait(false);
                        }

                        // WONT START_TLS from the server only says it will not be the TLS client,
                        // which it never is; nothing to answer.
                    }
                    else if (!sentFollows && (verb == Do || verb == Will))
                    {
                        // Any other option before TLS is refused; it is negotiated again inside
                        // TLS, where section 3.1 item 6 starts every option from WONT/DONT.
                        byte answer = verb == Do ? Wont : Dont;
                        await plain.WriteAsync(new byte[] { Iac, answer, b }, cancellationToken).ConfigureAwait(false);
                        await plain.FlushAsync(cancellationToken).ConfigureAwait(false);
                    }

                    break;

                case 3:
                    if (b == Iac)
                    {
                        state = 4;
                    }
                    else if (sbOption < 0)
                    {
                        sbOption = b;
                    }
                    else if (sbFirst < 0)
                    {
                        sbFirst = b;
                    }

                    break;

                case 4:
                    if (b == Se)
                    {
                        state = 0;
                        if (sentFollows && sbOption == StartTlsOption && sbFirst == StartTlsFollows)
                        {
                            // The host's FOLLOWS: the next byte is TLS (section 3).
                            return;
                        }
                    }
                    else
                    {
                        // IAC IAC inside a subnegotiation is a data 255.
                        if (sbOption < 0) sbOption = b;
                        else if (sbFirst < 0) sbFirst = b;
                        state = 3;
                    }

                    break;
            }
        }
    }

    /// <summary>
    /// The SHA-256 fingerprint of a certificate, as colon-separated upper-case hex pairs, the way
    /// browsers and OpenSSL (x509 -fingerprint -sha256) print it.
    /// </summary>
    /// <param name="certificate">
    /// The certificate.
    /// </param>
    /// <returns>
    /// The fingerprint, for example "3A:0F:...".
    /// </returns>
    public static string Fingerprint(X509Certificate certificate)
    {
        if (certificate == null) throw new ArgumentNullException(nameof(certificate));
        byte[] hash;
        using (var sha = SHA256.Create())
        {
            hash = sha.ComputeHash(certificate.GetRawCertData());
        }

        var text = new StringBuilder(hash.Length * 3);
        for (int i = 0; i < hash.Length; i++)
        {
            if (i > 0)
            {
                text.Append(':');
            }

            text.Append(hash[i].ToString("X2", CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }

    /// <summary>
    /// Says in plain words why a certificate failed the check.
    /// </summary>
    /// <param name="errors">
    /// What SslStream found.
    /// </param>
    /// <param name="chain">
    /// The chain it built, for the reason inside a chain error; may be null.
    /// </param>
    /// <param name="certificate">
    /// The certificate, for its name and dates; may be null.
    /// </param>
    /// <param name="host">
    /// The host name that was checked.
    /// </param>
    /// <returns>
    /// One sentence, or several joined by "; ".
    /// </returns>
    internal static string Explain(SslPolicyErrors errors, X509Chain? chain, X509Certificate2? certificate, string host)
    {
        var reasons = new StringBuilder();
        if ((errors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
        {
            Add(reasons, "the host sent no certificate");
        }

        if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0)
        {
            string name = certificate?.GetNameInfo(X509NameType.DnsName, false) ?? string.Empty;
            Add(reasons, "it was issued to " + (name.Length == 0 ? "another name" : "\"" + name + "\"") + ", not to \"" + host + "\"");
        }

        if ((errors & SslPolicyErrors.RemoteCertificateChainErrors) != 0)
        {
            bool said = false;
            if (chain != null)
            {
                X509ChainStatus[] status = chain.ChainStatus;
                for (int i = 0; i < status.Length; i++)
                {
                    string? reason = ChainReason(status[i], certificate);
                    if (reason != null)
                    {
                        Add(reasons, reason);
                        said = true;
                    }
                }
            }

            if (!said)
            {
                Add(reasons, "it does not lead to an authority this computer trusts");
            }
        }

        return reasons.ToString();
    }

    private static string? ChainReason(X509ChainStatus status, X509Certificate2? certificate)
    {
        switch (status.Status)
        {
            case X509ChainStatusFlags.NoError:
                return null;
            case X509ChainStatusFlags.UntrustedRoot:
                return "it is self-signed, or signed by an authority this computer does not trust";
            case X509ChainStatusFlags.PartialChain:
                return "the host did not send the certificates that lead to a trusted authority";
            case X509ChainStatusFlags.NotTimeValid:
                return certificate == null
                    ? "it has expired or is not valid yet"
                    : "it is valid only from " + certificate.NotBefore.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                      + " to " + certificate.NotAfter.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            case X509ChainStatusFlags.Revoked:
                return "it has been withdrawn (revoked) by the authority that signed it";
            case X509ChainStatusFlags.NotValidForUsage:
                return "it is not made for identifying a server";
            default:
                string text = status.StatusInformation == null ? string.Empty : status.StatusInformation.Trim();
                return text.Length == 0 ? status.Status.ToString() : text;
        }
    }

    private static void Add(StringBuilder reasons, string reason)
    {
        // The same chain reason can come once per certificate in the chain.
        if (reasons.ToString().IndexOf(reason, StringComparison.Ordinal) >= 0)
        {
            return;
        }

        if (reasons.Length > 0)
        {
            reasons.Append("; ");
        }

        reasons.Append(reason);
    }

    private static string RefusedMessage(string where, string problem, X509Certificate2 certificate)
    {
        return "TLS to " + where + ": the host's certificate was refused because " + problem
            + ". SHA-256 fingerprint " + Fingerprint(certificate)
            + ". If you know this is the right host, tick \"Accept an invalid certificate\" (tls_accept_invalid=true) to connect anyway";
    }

    /// <summary>
    /// The short mark the status bar shows for a connection: "TLS" for a checked certificate,
    /// "TLS (not trusted)" for one accepted without passing the check, "TLS ..." while the
    /// handshake has not finished, and null for a plain connection.
    /// </summary>
    /// <param name="connection">
    /// The tab's connection, or null.
    /// </param>
    /// <returns>
    /// The mark, or null.
    /// </returns>
    public static string? StatusMark(IConnection? connection)
    {
        if (!(connection is ITlsConnection tls) || !tls.UseTls)
        {
            return null;
        }

        TlsSessionInfo? info = tls.Tls;
        if (info == null)
        {
            return "TLS ...";
        }

        return info.Verified ? "TLS" : "TLS (not trusted)";
    }

    /// <summary>
    /// The connection info text of the status bar, "host | TLS | terminal", one rule for the main
    /// window and the popout window.
    /// </summary>
    /// <param name="host">
    /// The tab's host.
    /// </param>
    /// <param name="terminal">
    /// The tab's terminal.
    /// </param>
    /// <param name="connection">
    /// The tab's connection, for the TLS mark; null for none.
    /// </param>
    /// <returns>
    /// The text.
    /// </returns>
    public static string ConnectionInfoText(string host, string terminal, IConnection? connection)
    {
        string? mark = StatusMark(connection);
        return mark == null ? host + " | " + terminal : host + " | " + mark + " | " + terminal;
    }

    private static string ProtocolName(SslProtocols protocol)
    {
        // SslProtocols has no name for TLS 1.3 on netstandard2.1; its value is 12288.
        int value = (int)protocol;
        if (value == 12288) return "TLS 1.3";
        if (protocol == SslProtocols.Tls12) return "TLS 1.2";
        if (protocol == SslProtocols.Tls11) return "TLS 1.1";
        if (protocol == SslProtocols.Tls) return "TLS 1.0";
        return protocol.ToString();
    }
}

/// <summary>
/// What a TLS connection agreed, for the status bar, STATUS and the log.
/// </summary>
public sealed class TlsSessionInfo
{
    /// <summary>
    /// Creates the record.
    /// </summary>
    /// <param name="protocol">
    /// The TLS version, for example "TLS 1.3".
    /// </param>
    /// <param name="subject">
    /// The certificate's subject.
    /// </param>
    /// <param name="issuer">
    /// The certificate's issuer.
    /// </param>
    /// <param name="fingerprint">
    /// The certificate's SHA-256 fingerprint (TlsTransport.Fingerprint).
    /// </param>
    /// <param name="notAfter">
    /// The last day the certificate is valid, or null when there was none.
    /// </param>
    /// <param name="verified">
    /// True when the certificate passed the check.
    /// </param>
    /// <param name="problem">
    /// Why it failed the check when it was accepted anyway; null when it passed.
    /// </param>
    public TlsSessionInfo(string protocol, string subject, string issuer, string fingerprint, DateTime? notAfter, bool verified, string? problem)
    {
        Protocol = protocol;
        Subject = subject;
        Issuer = issuer;
        Fingerprint = fingerprint;
        NotAfter = notAfter;
        Verified = verified;
        Problem = problem;
    }

    /// <summary>
    /// Gets the TLS version, for example "TLS 1.3".
    /// </summary>
    public string Protocol { get; }

    /// <summary>
    /// Gets the certificate's subject.
    /// </summary>
    public string Subject { get; }

    /// <summary>
    /// Gets the certificate's issuer.
    /// </summary>
    public string Issuer { get; }

    /// <summary>
    /// Gets the certificate's SHA-256 fingerprint.
    /// </summary>
    public string Fingerprint { get; }

    /// <summary>
    /// Gets the last day the certificate is valid, or null.
    /// </summary>
    public DateTime? NotAfter { get; }

    /// <summary>
    /// Gets a value indicating whether the certificate passed the check.
    /// </summary>
    public bool Verified { get; }

    /// <summary>
    /// Gets why the certificate failed the check when it was accepted anyway, or null.
    /// </summary>
    public string? Problem { get; }

    /// <summary>
    /// One line for STATUS and the log: the version, whether the certificate was checked, and
    /// the fingerprint; with the reason when it was accepted without passing.
    /// </summary>
    /// <returns>
    /// The line.
    /// </returns>
    public string Describe()
    {
        var text = new StringBuilder(160);
        text.Append(Protocol).Append(", certificate ");
        if (Verified)
        {
            text.Append("checked and trusted");
        }
        else
        {
            text.Append("NOT trusted, accepted anyway because ").Append(Problem);
        }

        text.Append(", subject ").Append(Subject).Append(", SHA-256 fingerprint ").Append(Fingerprint);
        return text.ToString();
    }
}

/// <summary>
/// A connection that may run inside TLS (TlsTransport). The status bar and STATUS read it.
/// </summary>
public interface ITlsConnection
{
    /// <summary>
    /// Gets a value indicating whether the connection is made with TLS.
    /// </summary>
    bool UseTls { get; }

    /// <summary>
    /// Gets a value indicating whether TLS starts by telnet STARTTLS (option 46) on a plain
    /// connection rather than from the first byte. Only means something with <see cref="UseTls"/>.
    /// </summary>
    bool StartTls { get; }

    /// <summary>
    /// Gets a value indicating whether a certificate that fails the check is accepted.
    /// </summary>
    bool AcceptInvalidCertificate { get; }

    /// <summary>
    /// Gets what the current TLS connection agreed, or null when not connected or not TLS.
    /// </summary>
    TlsSessionInfo? Tls { get; }
}

/// <summary>
/// A TLS connection that failed: the certificate was refused, or the handshake did not complete.
/// The message says which and why, and gives a refused certificate's fingerprint.
/// </summary>
public sealed class TlsConnectException : IOException
{
    /// <summary>
    /// Creates the exception.
    /// </summary>
    /// <param name="message">
    /// What failed, in plain words.
    /// </param>
    /// <param name="inner">
    /// The SslStream error.
    /// </param>
    public TlsConnectException(string message, Exception? inner)
        : base(message, inner)
    {
    }
}
