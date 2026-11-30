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
/// telnet STARTTLS option (a plain connection that turns into TLS after negotiating it) is a
/// different thing and is not built (docs\PLAN.md).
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
