namespace Adstruo.ApiResponse;

/// <summary>A page of items, returned as <c>data</c></summary>
/// <param name="Items">Items in this page</param>
/// <param name="Page">Page number</param>
/// <param name="PageSize">Maximum items per page</param>
/// <param name="TotalItems">Items across all pages</param>
public record ApiPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems)
{
    /// <summary>Number of pages</summary>
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalItems / (double)PageSize) : 0;
}
