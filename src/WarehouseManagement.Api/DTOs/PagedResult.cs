namespace WarehouseManagement.Api.DTOs;

public class PagedResult<T>
{
    public PagedResult()
    {
        
    }

    public PagedResult(IEnumerable<T> data, int totalCount, int totalPages, int pageNumber, int pageSize)
    {
        Data = data;
        TotalCount = totalCount;
        TotalPages = totalPages;
        PageNumber = pageNumber;
        PageSize = pageSize;
    }

    public IEnumerable<T> Data { get; set; } = Enumerable.Empty<T>();
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
}
