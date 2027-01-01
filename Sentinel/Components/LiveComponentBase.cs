namespace Sentinel.Components;

using Microsoft.AspNetCore.Components;

public abstract class LiveComponentBase : OperatorComponentBase, IDisposable
{
    private bool _loading;

    private bool _loadOwed;

    private bool _disposed;

    [Inject]
    public required StoreChanges Changes { get; set; }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected abstract bool Shows(StoreChange change);

    protected abstract Task LoadAsync();

    protected virtual void Dispose(bool disposing)
    {
        _disposed = true;
        Changes.Changed -= OnChanged;
    }

    protected override Task OnOperatorReadyAsync()
    {
        if (_disposed)
        {
            return Task.CompletedTask;
        }

        Changes.Changed -= OnChanged;
        Changes.Changed += OnChanged;
        _loadOwed = true;
        return LoadOwedAsync();
    }

    private void OnChanged(StoreChange change) => _ = InvokeAsync(async () =>
    {
        if (!Shows(change))
        {
            return;
        }

        _loadOwed = true;
        try
        {
            await LoadOwedAsync();
            StateHasChanged();
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    });

    private async Task LoadOwedAsync()
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        try
        {
            while (_loadOwed && !_disposed)
            {
                _loadOwed = false;
                await LoadAsync();
            }
        }
        finally
        {
            _loading = false;
        }
    }
}
