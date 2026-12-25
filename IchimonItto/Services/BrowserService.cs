using Microsoft.JSInterop;

namespace IchimonItto.Services;

/// <summary>localStorageやクリップボードなど、ブラウザの機能を呼び出します。</summary>
public sealed class BrowserService(IJSRuntime jsRuntime)
{
    private readonly IJSRuntime _jsRuntime = jsRuntime;

    public ValueTask<string?> LoadAsync(string key)
    {
        return _jsRuntime.InvokeAsync<string?>("localStorage.getItem", key);
    }

    /// <summary>値を保存します。</summary>
    /// <returns>保存できた場合はtrue。容量不足などで保存できなかった場合はfalse。</returns>
    public async ValueTask<bool> TrySaveAsync(string key, string value)
    {
        return await TryInvokeAsync("localStorage.setItem", key, value);
    }

    public ValueTask<bool> TryCopyAsync(string text)
    {
        return TryInvokeAsync("navigator.clipboard.writeText", text);
    }

    public ValueTask<bool> ConfirmAsync(string message)
    {
        return _jsRuntime.InvokeAsync<bool>("confirm", message);
    }

    private async ValueTask<bool> TryInvokeAsync(string identifier, params object?[] args)
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (JSException)
        {
            return false;
        }
    }
}
