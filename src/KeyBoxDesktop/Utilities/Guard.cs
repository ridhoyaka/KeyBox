using System.Runtime.CompilerServices;

namespace KeyBoxDesktop.Utilities;

/// <summary>
/// Defensive programming helpers. Throws descriptive exceptions for invalid inputs.
/// </summary>
public static class Guard
{
    public static string NotNullOrWhiteSpace(
        string? value,
        [CallerArgumentExpression(nameof(value))] string paramName = "")
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"'{paramName}' tidak boleh kosong.", paramName);
        return value;
    }

    public static T NotNull<T>(
        T? value,
        [CallerArgumentExpression(nameof(value))] string paramName = "") where T : class
    {
        if (value is null)
            throw new ArgumentNullException(paramName, $"'{paramName}' tidak boleh null.");
        return value;
    }

    public static byte[] NotNullOrEmpty(
        byte[]? value,
        [CallerArgumentExpression(nameof(value))] string paramName = "")
    {
        if (value is null || value.Length == 0)
            throw new ArgumentException($"'{paramName}' tidak boleh null atau kosong.", paramName);
        return value;
    }

    public static void InRange(int value, int min, int max,
        [CallerArgumentExpression(nameof(value))] string paramName = "")
    {
        if (value < min || value > max)
            throw new ArgumentOutOfRangeException(paramName,
                $"'{paramName}' harus antara {min} dan {max}, diterima: {value}.");
    }
}
