using System;

internal static partial class LangExpiry
{
    internal const int ValidDays = 7;

    internal static DateTime ExpiryDate => BuildDate.AddDays(ValidDays);

    internal static string ExpiredMessage => "汉化已过期。";

    internal static bool IsExpired() => DateTime.Now.Date >= ExpiryDate;
}
