// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Net;
using System.Net.Mail;
using System.Text.Json;
using Anex.Application.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Anex.Infrastructure.External;

public sealed class AlertNotifier(IHttpClientFactory clients, IConfiguration configuration,
    ILogger logger) : IAlertNotifier
{
    public async Task NotifyAsync(AlertRuleView rule, AlertEventView alert, CancellationToken cancellationToken = default)
    {
        var channels = ParseChannels(rule.ChannelsJson);
        foreach (var channel in channels)
        {
            if (channel.Equals("Email", StringComparison.OrdinalIgnoreCase))
            {
                await SendEmailAsync(rule, alert, cancellationToken);
                continue;
            }

            var url = configuration[$"Notifications:{channel}:WebhookUrl"];
            if (string.IsNullOrWhiteSpace(url))
            {
                logger.LogInformation("Alert {AlertId} channel {Channel} has no endpoint configured", alert.Id, channel);
                continue;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(new
                {
                    alertId = alert.Id,
                    title = alert.Title,
                    category = alert.Category.ToString(),
                    severity = alert.Severity.ToString(),
                    status = alert.Status.ToString(),
                    organizationId = alert.OrganizationId,
                    securityEventId = alert.SecurityEventId
                })
            };
            using var response = await clients.CreateClient("notifications").SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Alert notification {AlertId} channel {Channel} returned {Status}", alert.Id, channel,
                    (int)response.StatusCode);
            }
        }
    }

    private async Task SendEmailAsync(AlertRuleView rule, AlertEventView alert, CancellationToken cancellationToken)
    {
        var host = configuration["Notifications:Email:SmtpHost"];
        if (string.IsNullOrWhiteSpace(host))
        {
            logger.LogInformation("Alert {AlertId} email channel has no SMTP host configured", alert.Id);
            return;
        }

        var port = configuration.GetValue("Notifications:Email:SmtpPort", 25);
        using var client = new SmtpClient(host, port);
        var enableSsl = configuration.GetValue("Notifications:Email:EnableSsl", false);
        client.EnableSsl = enableSsl;
        var username = configuration["Notifications:Email:Username"];
        if (!string.IsNullOrWhiteSpace(username))
        {
            client.UseDefaultCredentials = false;
            client.Credentials = new NetworkCredential(username, configuration["Notifications:Email:Password"]);
        }

        using var message = new MailMessage(configuration["Notifications:Email:From"] ?? "anex@localhost",
            configuration["Notifications:Email:DefaultRecipient"] ?? "admin@localhost", $"[Anex] {alert.Title}",
            $"{alert.Category}/{alert.Severity}: {alert.Title}\nOrganization: {alert.OrganizationId}\nStatus: {alert.Status}");
        await client.SendMailAsync(message, cancellationToken);
    }

    private static IEnumerable<string> ParseChannels(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            yield break;
        }

        string[]? channels = null;
        try
        {
            channels = JsonSerializer.Deserialize<string[]>(json);
        }
        catch (JsonException)
        {
        }

        foreach (var channel in channels ?? [])
        {
            yield return channel;
        }
    }
}
