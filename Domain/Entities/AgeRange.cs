using System.Text.RegularExpressions;

namespace ILMTOP.Domain.Entities;

public static partial class AgeRange
{
    public const int DefaultMin = 2;
    public const int DefaultMax = 18;

    /// <summary>Разбирает строки вида «6–13 лет», «6-13», «от 5 лет», «7+».</summary>
    public static (int Min, int Max) Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return (DefaultMin, DefaultMax);

        var numbers = NumberPattern().Matches(value)
            .Select(match => int.Parse(match.Value))
            .Where(number => number is >= 0 and <= 99)
            .ToArray();

        return numbers.Length switch
        {
            0 => (DefaultMin, DefaultMax),
            1 => (numbers[0], Math.Max(numbers[0], DefaultMax)),
            _ => (Math.Min(numbers[0], numbers[1]), Math.Max(numbers[0], numbers[1]))
        };
    }

    [GeneratedRegex(@"\d{1,2}")]
    private static partial Regex NumberPattern();
}
