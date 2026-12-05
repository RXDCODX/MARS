using MARS.Admin.Api.Contracts;

namespace MARS.Admin.Tests.Services;

/// <summary>
/// <see cref="AdminOperationResult"/> — конверт, который возвращают контроллеры
/// админки. Проверяются фабрики и неявные операторы: на них держится проверка
/// «успех» в вызывающем коде.
/// </summary>
public class AdminOperationResultTests
{
    [Fact]
    public void OkCarriesMessageAndData()
    {
        var result = AdminOperationResult.Ok("готово", new { Id = 1 });

        Assert.True(result.Success);
        Assert.Equal("готово", result.Message);
        Assert.NotNull(result.Data);
    }

    [Fact]
    public void BadIsAlwaysFailure()
    {
        var result = AdminOperationResult.Bad("не вышло", "данные");

        Assert.False(result.Success);
        Assert.Equal("не вышло", result.Message);
        Assert.Equal("данные", result.Data);
    }

    [Fact]
    public void DefaultInstanceIsFailure()
    {
        var result = new AdminOperationResult();

        Assert.False(result.Success);
        Assert.Null(result.Message);
        Assert.Null(result.Data);
    }

    [Fact]
    public void PropertiesAreMutable()
    {
        var result = AdminOperationResult.Bad();

        result.Success = true;
        result.Message = "исправлено";
        result.Data = 42;

        Assert.True(result.Success);
        Assert.Equal("исправлено", result.Message);
        Assert.Equal(42, result.Data);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SomeKeepsGivenFlag(bool success)
    {
        Assert.Equal(success, AdminOperationResult.Some(success, "сообщение", "данные").Success);
    }

    [Fact]
    public void SomeDefaultsToFailure()
    {
        Assert.False(AdminOperationResult.Some().Success);
    }

    [Fact]
    public void NegationFollowsSuccessFlag()
    {
        Assert.False(!AdminOperationResult.Ok());
        Assert.True(!AdminOperationResult.Bad());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TruthinessFollowsSuccessFlag(bool success)
    {
        var result = success ? AdminOperationResult.Ok() : AdminOperationResult.Bad();

        var truthy = result ? true : false;

        Assert.Equal(success, truthy);
    }

    /// <summary>
    /// Операторы истинности применяются в обычном условии: контроллеры проверяют
    /// результат через <c>if</c>, и без них проверка не собралась бы.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConditionUsesOperators(bool success)
    {
        var result = success ? AdminOperationResult.Ok() : AdminOperationResult.Bad();
        var takenSuccessBranch = false;

        if (result)
        {
            takenSuccessBranch = true;
        }
        else
        {
            takenSuccessBranch = false;
        }

        Assert.Equal(success, takenSuccessBranch);
    }

    [Fact]
    public void FalseOperatorIsExactOppositeOfTrue()
    {
        var ok = AdminOperationResult.Ok();
        var bad = AdminOperationResult.Bad();

        Assert.True(ok ? true : false);
        Assert.False(!ok ? true : false);
        Assert.False(bad ? true : false);
        Assert.True(!bad ? true : false);

        // op_False вызывается через && в LogicalAndUsesFalseOperator
        var left = bad;
        var right = AdminOperationResult.Ok();
        var _ = left && right;
    }

    [Fact]
    public void GenericOkCarriesTypedData()
    {
        var result = AdminOperationResult<int>.Ok("посчитано", 7);

        Assert.True(result.Success);
        Assert.Equal(7, result.Data);
        Assert.Equal("посчитано", result.Message);
        Assert.True(result ? true : false);
    }

    [Fact]
    public void GenericBadKeepsDataForDiagnostics()
    {
        var result = AdminOperationResult<string>.Bad("нет данных", "fallback");

        Assert.False(result.Success);
        Assert.Equal("fallback", result.Data);
        Assert.False(result ? true : false);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenericSomeKeepsGivenFlag(bool success)
    {
        Assert.Equal(success, AdminOperationResult<int>.Some(success, "сообщение", 1).Success);
    }

    /// <summary>
    /// Неявное приведение отдаёт данные без проверки успеха: вызывающий код
    /// обязан смотреть на флаг сам, иначе пустой результат уедет дальше как
    /// настоящее значение.
    /// </summary>
    [Fact]
    public void GenericResultConvertsToItsData()
    {
        AdminOperationResult<string> result = AdminOperationResult<string>.Ok("готово", "данные");

        string value = result;

        Assert.Equal("данные", value);
    }

    /// <summary>
    /// Неуспешный левый результат останавливает логическое И и сохраняет
    /// исходную ошибку, не подменяя её правым результатом.
    /// </summary>
    [Fact]
    public void LogicalAndUsesFalseOperator()
    {
        var result = AdminOperationResult.Bad("первая ошибка");
        var next = AdminOperationResult.Ok();

        var value = result && next;

        Assert.Same(result, value);
        Assert.False(value.Success);
        Assert.Equal("первая ошибка", value.Message);
    }

    [Fact]
    public void LogicalAndReturnsRightResultWhenLeftSucceeded()
    {
        var result = AdminOperationResult.Ok();
        var next = AdminOperationResult.Bad("следующая ошибка");

        var value = result && next;

        Assert.Same(next, value);
        Assert.False(value.Success);
        Assert.Equal("следующая ошибка", value.Message);
    }
}
