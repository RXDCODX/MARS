using System;

namespace MARS.Commands.Application.Services.Entitys;

/// <summary>
/// Ошибка разбора параметров команды с готовым для показа пользователю текстом.
/// </summary>
public class CommandParameterException(string message) : ArgumentException(message);
