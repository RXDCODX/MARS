using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using DSharpPlus;
using DSharpPlus.Entities;

namespace MARS.Discord.Tests.Services;

/// <summary>
/// DSharpPlus создаёт interaction, guild и member внутри gateway-клиента, а
/// публичных конструкторов с нужным состоянием нет. Для проверки маршрутизации
/// и синхронизации команды состояние собирается отражением.
/// </summary>
internal static class DSharpPlusTestFactory
{
    public static DiscordClient CreateClient(params DiscordGuild[] guilds)
    {
        var client = (DiscordClient)RuntimeHelpers.GetUninitializedObject(typeof(DiscordClient));
        var dictionary = new ConcurrentDictionary<ulong, DiscordGuild>();
        foreach (var guild in guilds)
        {
            dictionary[GetId(guild)] = guild;
        }

        SetField(client, typeof(DiscordClient), "guilds", dictionary);
        return client;
    }

    public static DiscordGuild CreateGuild(ulong id, ulong ownerId)
    {
        var guild = (DiscordGuild)RuntimeHelpers.GetUninitializedObject(typeof(DiscordGuild));
        SetProperty(guild, "Id", id);
        SetProperty(guild, "OwnerId", ownerId);
        var everyone = (DiscordRole)RuntimeHelpers.GetUninitializedObject(typeof(DiscordRole));
        SetProperty(everyone, "Permissions", DiscordPermissions.None);
        SetField(
            guild,
            typeof(DiscordGuild),
            "roles",
            new ConcurrentDictionary<ulong, DiscordRole> { [id] = everyone }
        );
        return guild;
    }

    public static DiscordMember CreateMember(
        ulong id,
        ulong guildId,
        DiscordClient client,
        string username,
        string? globalName = null,
        string? nickname = null
    )
    {
        var userCache = EnsureUserCache(client);
        userCache[id] = CreateUser(id, username, globalName);

        var member = (DiscordMember)RuntimeHelpers.GetUninitializedObject(typeof(DiscordMember));
        SetProperty(member, "Discord", client);
        SetProperty(member, "Id", id);
        SetField(member, typeof(DiscordMember), "guild_id", guildId);
        SetField(member, typeof(DiscordMember), "role_ids", new List<ulong>());
        SetField(member, typeof(DiscordMember), "<Nickname>k__BackingField", nickname);
        return member;
    }

    private static ConcurrentDictionary<ulong, DiscordUser> EnsureUserCache(DiscordClient client)
    {
        var field = FindField(
            typeof(DSharpPlus.BaseDiscordClient),
            typeof(ConcurrentDictionary<ulong, DiscordUser>)
        );
        var cache = (ConcurrentDictionary<ulong, DiscordUser>?)field.GetValue(client);
        if (cache is null)
        {
            cache = new ConcurrentDictionary<ulong, DiscordUser>();
            field.SetValue(client, cache);
        }

        return cache;
    }

    private static System.Reflection.FieldInfo FindField(Type type, Type fieldType)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var field = current
                .GetFields(
                    BindingFlags.Instance
                        | BindingFlags.Public
                        | BindingFlags.NonPublic
                        | BindingFlags.DeclaredOnly
                )
                .FirstOrDefault(candidate =>
                    candidate.FieldType == fieldType
                    && candidate.Name.Contains("UserCache", StringComparison.Ordinal)
                );
            if (field is not null)
            {
                return field;
            }
        }

        throw new MissingFieldException(type.FullName, "UserCache");
    }

    public static DiscordUser CreateUser(ulong id, string username, string? globalName = null)
    {
        var user = (DiscordUser)RuntimeHelpers.GetUninitializedObject(typeof(DiscordUser));
        SetProperty(user, "Id", id);
        SetProperty(user, "Username", username);
        SetProperty(user, "GlobalName", globalName);
        return user;
    }

    public static DiscordInteraction CreateInteraction(
        string? commandName,
        string? input,
        ulong? guildId,
        ulong channelId,
        DiscordUser? user,
        DiscordClient? client = null,
        DiscordInteractionType type = DiscordInteractionType.ApplicationCommand
    )
    {
        var interaction = (DiscordInteraction)
            RuntimeHelpers.GetUninitializedObject(typeof(DiscordInteraction));
        SetProperty(interaction, "Type", type);
        SetProperty(interaction, "GuildId", guildId);
        SetProperty(interaction, "ChannelId", channelId);
        SetProperty(interaction, "User", user);
        SetProperty(interaction, "Token", "interaction-secret-token");
        if (client is not null)
        {
            SetProperty(interaction, "Discord", client);
        }

        if (commandName is not null)
        {
            var data = new DiscordInteractionData();
            SetProperty(data, "Name", commandName);
            if (input is not null)
            {
                var option = new DiscordInteractionDataOption();
                SetProperty(option, "Name", "input");
                SetProperty(option, "Type", DiscordApplicationCommandOptionType.String);
                SetProperty(option, "RawValue", input);
                SetProperty(data, "Options", new List<DiscordInteractionDataOption> { option });
            }

            SetProperty(interaction, "Data", data);
        }

        return interaction;
    }

    private static ulong GetId(SnowflakeObject entity)
    {
        return (ulong)FindProperty(typeof(SnowflakeObject), "Id").GetValue(entity)!;
    }

    private static void SetProperty(object target, string name, object? value)
    {
        var property = FindProperty(target.GetType(), name);
        property.SetValue(target, value);
    }

    private static PropertyInfo FindProperty(Type type, string name)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var property = current.GetProperty(
                name,
                BindingFlags.Instance
                    | BindingFlags.Public
                    | BindingFlags.NonPublic
                    | BindingFlags.DeclaredOnly
            );
            if (property is not null)
            {
                return property;
            }
        }

        throw new MissingMemberException(type.FullName, name);
    }

    private static void SetField(object target, Type declaringType, string name, object? value)
    {
        var field = declaringType.GetField(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
        );
        if (field is null)
        {
            throw new MissingFieldException(declaringType.FullName, name);
        }

        field.SetValue(target, value);
    }
}
