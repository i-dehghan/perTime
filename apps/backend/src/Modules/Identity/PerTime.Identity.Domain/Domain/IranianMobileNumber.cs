using System.Diagnostics.CodeAnalysis;

namespace PerTime.Identity;

public sealed record IranianMobileNumber
{
    private IranianMobileNumber(string canonicalValue)
    {
        CanonicalValue = canonicalValue;
    }

    public string CanonicalValue { get; }

    public static bool TryParse(string? input, [NotNullWhen(true)] out IranianMobileNumber? number)
    {
        number = null;
        if (input is null || input.Length > 64)
        {
            return false;
        }

        Span<char> buffer = stackalloc char[input.Length];
        var length = 0;
        foreach (var character in input.AsSpan().Trim())
        {
            if (character is ' ' or '-')
            {
                continue;
            }

            buffer[length++] = character switch
            {
                >= '۰' and <= '۹' => (char)('0' + character - '۰'),
                >= '٠' and <= '٩' => (char)('0' + character - '٠'),
                _ => character
            };
        }

        ReadOnlySpan<char> digits = buffer[..length];
        if (digits.StartsWith("+98", StringComparison.Ordinal))
        {
            digits = digits[3..];
        }
        else if (digits.StartsWith("0098", StringComparison.Ordinal))
        {
            digits = digits[4..];
        }
        else if (digits.StartsWith("0", StringComparison.Ordinal))
        {
            digits = digits[1..];
        }
        else
        {
            return false;
        }

        if (digits.Length != 10 || digits[0] != '9' || digits[1] is '4' or '6' ||
            digits.ContainsAnyExceptInRange('0', '9'))
        {
            return false;
        }

        number = new IranianMobileNumber(string.Concat("+98", digits));
        return true;
    }

    public override string ToString() => nameof(IranianMobileNumber);
}
