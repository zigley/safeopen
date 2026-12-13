#include "SafeOpenCommand.h"

#include <string>
#include <vector>

namespace
{
    long g_dllRefCount = 0;

    HRESULT LaunchSafeOpen(const std::wstring& filePath)
    {
        // App execution alias registered by the MSIX package (on PATH via WindowsApps).
        std::wstring args = L"\"";
        args += filePath;
        args += L"\"";

        const HINSTANCE result = ShellExecuteW(
            nullptr,
            L"open",
            L"SafeOpen.exe",
            args.c_str(),
            nullptr,
            SW_SHOWNORMAL);

        return reinterpret_cast<INT_PTR>(result) > 32 ? S_OK : E_FAIL;
    }
}

void DllAddRef()
{
    InterlockedIncrement(&g_dllRefCount);
}

void DllRelease()
{
    InterlockedDecrement(&g_dllRefCount);
}

extern "C" long SafeOpenDllGetRefCount()
{
    return g_dllRefCount;
}

SafeOpenCommand::SafeOpenCommand()
    : m_refCount(1)
{
    DllAddRef();
}

SafeOpenCommand::~SafeOpenCommand()
{
    DllRelease();
}

IFACEMETHODIMP SafeOpenCommand::QueryInterface(REFIID riid, void** ppv)
{
    static const QITAB qit[] =
    {
        QITABENT(SafeOpenCommand, IExplorerCommand),
        { 0 },
    };
    return QISearch(this, qit, riid, ppv);
}

IFACEMETHODIMP_(ULONG) SafeOpenCommand::AddRef()
{
    return InterlockedIncrement(&m_refCount);
}

IFACEMETHODIMP_(ULONG) SafeOpenCommand::Release()
{
    const long count = InterlockedDecrement(&m_refCount);
    if (count == 0)
    {
        delete this;
    }
    return count;
}

IFACEMETHODIMP SafeOpenCommand::GetTitle(IShellItemArray*, PWSTR* name)
{
    return SHStrDupW(L"Safe Open", name);
}

IFACEMETHODIMP SafeOpenCommand::GetIcon(IShellItemArray*, PWSTR* icon)
{
    // Prefer the packaged app executable as the icon source.
    return SHStrDupW(L"SafeOpen.exe", icon);
}

IFACEMETHODIMP SafeOpenCommand::GetToolTip(IShellItemArray*, PWSTR* tip)
{
    *tip = nullptr;
    return E_NOTIMPL;
}

IFACEMETHODIMP SafeOpenCommand::GetCanonicalName(GUID* guid)
{
    *guid = __uuidof(SafeOpenCommand);
    return S_OK;
}

IFACEMETHODIMP SafeOpenCommand::GetState(IShellItemArray*, BOOL, EXPCMDSTATE* cmdState)
{
    *cmdState = ECS_ENABLED;
    return S_OK;
}

IFACEMETHODIMP SafeOpenCommand::GetFlags(EXPCMDFLAGS* flags)
{
    *flags = ECF_DEFAULT;
    return S_OK;
}

IFACEMETHODIMP SafeOpenCommand::EnumSubCommands(IEnumExplorerCommand** enumCommands)
{
    *enumCommands = nullptr;
    return E_NOTIMPL;
}

IFACEMETHODIMP SafeOpenCommand::Invoke(IShellItemArray* items, IBindCtx*)
{
    if (items == nullptr)
    {
        return E_INVALIDARG;
    }

    DWORD count = 0;
    HRESULT hr = items->GetCount(&count);
    if (FAILED(hr) || count == 0)
    {
        return hr;
    }

    // Process the first selected file (SafeOpen is single-file oriented).
    IShellItem* item = nullptr;
    hr = items->GetItemAt(0, &item);
    if (FAILED(hr) || item == nullptr)
    {
        return hr;
    }

    PWSTR path = nullptr;
    hr = item->GetDisplayName(SIGDN_FILESYSPATH, &path);
    item->Release();
    if (FAILED(hr) || path == nullptr)
    {
        return hr;
    }

    hr = LaunchSafeOpen(path);
    CoTaskMemFree(path);
    return hr;
}

SafeOpenClassFactory::SafeOpenClassFactory()
    : m_refCount(1)
{
    DllAddRef();
}

SafeOpenClassFactory::~SafeOpenClassFactory()
{
    DllRelease();
}

IFACEMETHODIMP SafeOpenClassFactory::QueryInterface(REFIID riid, void** ppv)
{
    static const QITAB qit[] =
    {
        QITABENT(SafeOpenClassFactory, IClassFactory),
        { 0 },
    };
    return QISearch(this, qit, riid, ppv);
}

IFACEMETHODIMP_(ULONG) SafeOpenClassFactory::AddRef()
{
    return InterlockedIncrement(&m_refCount);
}

IFACEMETHODIMP_(ULONG) SafeOpenClassFactory::Release()
{
    const long count = InterlockedDecrement(&m_refCount);
    if (count == 0)
    {
        delete this;
    }
    return count;
}

IFACEMETHODIMP SafeOpenClassFactory::CreateInstance(IUnknown* outer, REFIID riid, void** ppv)
{
    *ppv = nullptr;
    if (outer != nullptr)
    {
        return CLASS_E_NOAGGREGATION;
    }

    auto* command = new (std::nothrow) SafeOpenCommand();
    if (command == nullptr)
    {
        return E_OUTOFMEMORY;
    }

    const HRESULT hr = command->QueryInterface(riid, ppv);
    command->Release();
    return hr;
}

IFACEMETHODIMP SafeOpenClassFactory::LockServer(BOOL lock)
{
    if (lock)
    {
        DllAddRef();
    }
    else
    {
        DllRelease();
    }
    return S_OK;
}
