using InnSide.Contracts.Properties;

namespace InnSide.UI.Services;

/// <summary>
/// The property's departments and locations, loaded once per session. The MVP has no screens
/// that change them, so the pickers and boards can share one copy.
/// </summary>
public sealed class PropertyCatalog(InnSideApiClient api)
{
    private Task<IReadOnlyList<DepartmentDto>>? _departments;
    private Task<IReadOnlyList<LocationDto>>? _locations;

    public Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync() =>
        Cached(ref _departments, () => api.GetDepartmentsAsync());

    public Task<IReadOnlyList<LocationDto>> GetLocationsAsync() =>
        Cached(ref _locations, () => api.GetLocationsAsync());

    // A failed load isn't kept, so the next caller tries again.
    private static Task<T> Cached<T>(ref Task<T>? cache, Func<Task<T>> load)
    {
        if (cache is null || cache.IsFaulted || cache.IsCanceled)
        {
            cache = load();
        }

        return cache;
    }
}
