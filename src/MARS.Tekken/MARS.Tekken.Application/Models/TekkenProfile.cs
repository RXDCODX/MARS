namespace MARS.Tekken.Application.Models;

public sealed record TekkenProfile(
    string? PUserId,
    string? PlayerName,
    string? PolarisId,
    string? OnlineId,
    int? Platform,
    string? MainCharaId,
    int? MainCharaRank,
    int? MainCharaRankPoint,
    int? TekkenPower
);
