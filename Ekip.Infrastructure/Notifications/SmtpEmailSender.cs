using System.Net;
using System.Net.Mail;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Auth;
using Ekip.Domain.Results;
using Microsoft.Extensions.Logging;

namespace Ekip.Infrastructure.Notifications;

internal sealed class SmtpEmailSender(
    NotificationDeliveryOptions options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task<Result> SendOtpAsync(
        string email,
        string code,
        OtpPurpose purpose,
        TimeSpan expiresIn,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var (subject, body) = BuildOtpMessage(purpose, code, expiresIn);

            using var message = new MailMessage
            {
                From = new MailAddress(options.SmtpFromAddress, options.SmtpFromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };

            message.To.Add(email.Trim());

            using var client = new SmtpClient(options.SmtpHost, options.SmtpPort)
            {
                EnableSsl = options.SmtpEnableSsl,
                Timeout = options.SmtpTimeoutSeconds * 1000
            };

            if (!string.IsNullOrWhiteSpace(options.SmtpUsername))
            {
                client.Credentials = new NetworkCredential(options.SmtpUsername, options.SmtpPassword);
            }

            await client.SendMailAsync(message, cancellationToken);
            return Result.Success();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "SMTP OTP delivery failed for purpose '{Purpose}'.", purpose);
            return AuthErrors.OtpDeliveryFailed;
        }
    }

    private static (string Subject, string Body) BuildOtpMessage(
        OtpPurpose purpose,
        string code,
        TimeSpan expiresIn)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(expiresIn.TotalMinutes));

        return purpose switch
        {
            OtpPurpose.RegisterVerification => (
                "Ekip Verification Code",
                $"Your Ekip registration verification code is: {code}\nThis code expires in {minutes} minutes."),
            OtpPurpose.Login => (
                "Ekip Login Code",
                $"Your Ekip one-time login code is: {code}\nThis code expires in {minutes} minutes."),
            OtpPurpose.ResetPassword => (
                "Ekip Password Reset Code",
                $"Your Ekip password reset code is: {code}\nThis code expires in {minutes} minutes. If you did not request this, ignore this email."),
            OtpPurpose.TwoFactor => (
                "Ekip Two-Factor Verification Code",
                $"Your Ekip two-factor verification code is: {code}\nThis code expires in {minutes} minutes."),
            _ => (
                "Ekip Security Code",
                $"Your Ekip verification code is: {code}\nThis code expires in {minutes} minutes.")
        };
    }
}