using System.Diagnostics.CodeAnalysis;
using MARS.Shared.Constants.Twitch;
using MARS.Shared.Kernel.Observability;
using MARS.Twitch.Domain.Entities;
using MARS.Twitch.Infrastructure.Data;
using MARS.Twitch.Infrastructure.Extensions;
using MARS.Twitch.Infrastructure.Services.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TwitchLib.Client.Events;
using TwitchLib.Client.Interfaces;

namespace MARS.Twitch.Infrastructure.Services.AutoMessages;

[ExcludeFromCodeCoverage]
public class AutoMessagesHandler(
    ITwitchClient client,
    ILogger<AutoMessagesHandler> logger,
    IDbContextFactory<TwitchDbContext> dbContextFactory,
    IHostApplicationLifetime applicationLifetime,
    ITwitchEventValidationService validator,
    IBusinessActivityLogger businessActivity
) : BackgroundService
{
    private const string Channel = TwitchConstants.Channel;

    /// <summary>
    /// Не делать меньше 2
    /// </summary>
    private const int Capacity = 3;
    private readonly Queue<AutoMessage> _queue = new(Capacity);

    private int MessagesCounter { get; set; }
    private DateTime LastPostDateTime { get; set; } = DateTime.MinValue;

    public async Task OnMessageReceived(object? sender, OnMessageReceivedArgs args)
    {
        var result = await validator
            .ForMessageReceived(args)
            .RequireChannel()
            .SkipBlacklisted()
            .ValidateWithResponseAsync(args.ChatMessage.Username);

        if (result.IsInvalid)
        {
            return;
        }

        MessagesCounter++;

        if (MessagesCounter >= 70 && LastPostDateTime.Add(TimeSpan.FromMinutes(45)) < DateTime.Now)
        {
            await ExecuteAutoMessage();
        }
    }

    public async Task ExecuteAutoMessage()
    {
        await Task.Run(async () =>
        {
            try
            {
                await using var dbContext = await dbContextFactory.CreateDbContextAsync();
                var messages = dbContext
                    .AutoMessages.AsNoTracking()
                    .AsEnumerable()
                    .Where(e => _queue.All(message => message.Id != e.Id))
                    .ToArray();

                if (messages.Length != 0)
                {
                    var index = Random.Shared.Next(0, messages.Length - 1);
                    var message = messages.ElementAt(index);

                    await client.SendMessageAsync(Channel, message.Message);

                    while (_queue.Count > Capacity - 1)
                    {
                        _queue.Dequeue();
                    }

                    _queue.Enqueue(message);

                    LastPostDateTime = DateTime.Now;
                    MessagesCounter = 0;

                    businessActivity.Log(
                        new BusinessActivity
                        {
                            Category = "chat",
                            Action = "auto-message-sent",
                            Outcome = BusinessActivityOutcome.Succeeded,
                            ActorType = "system",
                            ActorDisplayName = "MARS.Twitch",
                            Platform = "Twitch",
                            SubjectType = "channel",
                            SubjectId = Channel,
                            Summary = "отправил авто-сообщение в чат",
                        }
                    );
                }
                else
                {
                    throw new NullReferenceException(
                        $"нету сообщений почему то в {nameof(AutoMessagesHandler)}"
                    );
                }
            }
            catch (Exception exception)
            {
                logger.LogException(exception);
                businessActivity.Log(
                    new BusinessActivity
                    {
                        Category = "chat",
                        Action = "auto-message-sent",
                        Outcome = BusinessActivityOutcome.Failed,
                        ActorType = "system",
                        ActorDisplayName = "MARS.Twitch",
                        Platform = "Twitch",
                        SubjectType = "channel",
                        SubjectId = Channel,
                        Summary = "не удалось отправить авто-сообщение в чат",
                        Level = BusinessActivityLevel.Error,
                    },
                    exception
                );
            }
        });
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!client.IsConnected)
        {
            client.OnConnected += Connect;
        }
        else
        {
            if (
                !client.JoinedChannels.Any(e =>
                    e.Channel.Equals(Channel, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                await client.JoinChannelAsync(Channel);
            }
        }

        applicationLifetime.ApplicationStarted.Register(() =>
        {
            client.OnMessageReceived += OnMessageReceived;
        });
        await Task.CompletedTask;

        async Task Connect(object? sender, OnConnectedEventArgs onConnectedArgs)
        {
            if (
                !client.JoinedChannels.Any(e =>
                    e.Channel.Equals(Channel, StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                await client.JoinChannelAsync(Channel);
                client.OnConnected -= Connect;
            }
        }
    }
}
