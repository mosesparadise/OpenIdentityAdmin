using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Registration;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Worker.Features.Recovery;

/// <summary>Delivers an issuer address and one private single-use code over an explicitly configured SMTP relay.</summary>
internal sealed class RecoveryMail
{
    private const string Prefix = "RecoveryMail:", Subject = "Account recovery", User = "Username", Password = "Password";
    private const string ResetPath = "/account/recovery/reset", ConfirmPath = "/account/recovery/confirm-address";
    private const string Issuer = "Issuer", Host = "Host", Port = "Port", From = "From", Key = "Key", Root = "/";
    private const string IdFormat = "N", Invalid = "Invalid recovery delivery configuration.", Incomplete = "Recovery delivery configuration is incomplete.";
    private static readonly CompositeFormat Instructions = CompositeFormat.Parse("Open {0} and enter this single-use code:\n\n{1:N}.{2}\n\nIf you did not expect this message, you can ignore it.");
    private readonly byte[] key;
    private readonly Uri issuer;
    private readonly MailAddress sender;
    private readonly string host;
    private readonly int port;
    private readonly NetworkCredential? credentials;
    private readonly bool tls;

    /// <summary>Requires a fixed HTTPS issuer and an authenticated transport boundary. Local plaintext is limited to a loopback test sink.</summary>
    internal RecoveryMail(IConfiguration config, bool development)
    {
        const int KeySize = 32;
        host = Required(config, Host);
        key = new byte[KeySize];
        var from = Required(config, From);
        if (!Uri.TryCreate(Required(config, Issuer), UriKind.Absolute, out var origin) ||
            origin.Scheme != Uri.UriSchemeHttps || origin.UserInfo.Length != 0 || origin.PathAndQuery != Root || origin.Fragment.Length != 0 ||
            !MailAddress.TryCreate(from, out var envelope) || envelope.Address != from ||
            !int.TryParse(Required(config, Port), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out port) ||
            port is < 1 or > IPEndPoint.MaxPort || !Convert.TryFromBase64String(Required(config, Key), key, out var size) || size != KeySize)
        {
            throw new InvalidOperationException(Invalid);
        }
        issuer = origin;
        sender = envelope;
        tls = !development || !IPAddress.TryParse(host, out var address) || !IPAddress.IsLoopback(address);
        if (config[Prefix + User] is { Length: > 0 } username)
        {
            credentials = new NetworkCredential(username, Required(config, Password));
        }
    }

    /// <summary>Checks key separation on the worker without sharing its recovery key with the issuer.</summary>
    internal static RegistrationProtection? ReadRegistration(IConfiguration config, RecoveryMail? mail) =>
        RegistrationProtection.Read(config, mail?.issuer, mail?.key);

    /// <summary>Requires explicit activation with the same issuer and a key distinct from the worker proof key.</summary>
    internal static SelfServiceResetPolicy? ReadSelfService(IConfiguration config, RecoveryMail? mail) =>
        SelfServiceResetPolicy.Read(config, mail?.issuer, mail?.key);

    /// <summary>Reconstructs the same request-specific random-looking proof after restart without storing a bearer secret in the database.</summary>
    internal byte[] Token(RecoveryRequest row) => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(row.Id.ToString(IdFormat) + row.Binding));

    /// <summary>Sends the original code and fixed issuer page. The credential stays out of URLs and recipient-visible headers.</summary>
    internal Task SendAsync(RecoveryRequest row, MailAddress recipient, byte[] secret, CancellationToken token)
    {
        var page = new Uri(issuer, row.SelfService ? SelfServiceResetPolicy.Finish : row.ConfirmAddress ? ConfirmPath : ResetPath);
        return DeliverAsync(recipient, Subject, page, row.Id, WebEncoders.Base64UrlEncode(secret), token);
    }

    /// <summary>Uses the separate registration page and subject with the same validated relay and fixed issuer origin.</summary>
    internal Task SendRegistrationAsync(MailAddress recipient, Guid id, string proof, CancellationToken token)
    {
        const string RegistrationSubject = "Account registration";
        return DeliverAsync(recipient, RegistrationSubject, new Uri(issuer, RegistrationProtection.Complete), id, proof, token);
    }

    /// <summary>Delivers the purpose-specific code in the body of a single-recipient message.</summary>
    private async Task DeliverAsync(MailAddress recipient, string subject, Uri page, Guid id, string proof, CancellationToken token)
    {
        using var message = new MailMessage(sender, recipient)
        {
            Subject = subject,
            Body = string.Format(System.Globalization.CultureInfo.InvariantCulture, Instructions, page.AbsoluteUri, id, proof)
        };
        using var smtp = new SmtpClient(host, port) { EnableSsl = tls, UseDefaultCredentials = false, Credentials = credentials };
        await smtp.SendMailAsync(message, token);
    }

    /// <summary>Fails startup for partial delivery configuration without emitting configuration values.</summary>
    private static string Required(IConfiguration config, string key) => config[Prefix + key] is { Length: > 0 } value
        ? value : throw new InvalidOperationException(Incomplete);
}
