using System.Globalization;

namespace Plates.Api;

/// <summary>
/// The one name order for user-facing lists (Catalogue, coaches). The database collation is not Lithuanian, so lists
/// are sorted in memory with this comparer.
/// </summary>
public static class LithuanianOrder
{
    public static readonly StringComparer Names = StringComparer.Create(CultureInfo.GetCultureInfo("lt-LT"), ignoreCase: false);
}
