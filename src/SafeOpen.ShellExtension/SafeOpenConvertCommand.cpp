#include "SafeOpenConvertCommand.h"
#include "SafeOpenCommand.h"

#include <string>
#include <vector>

namespace
{
    HRESULT LaunchSafeOpenConvert(const std::vector<std::wstring>& filePaths)
    {
        if (filePaths.empty())
        {
            return E_INVALIDARG;
        }

        std::wstring args = L"--convert";
        for (const auto& path : filePaths)
        {
            args += L" \"";
            args += path;
            args += L"\"";
        }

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

SafeOpenConvertCommand::SafeOpenConvertCommand()
    : m_refCount(1)
{
    DllAddRef();
}

SafeOpenConvertCommand::~SafeOpenConvertCommand()
{
    DllRelease();
}

IFACEMETHODIMP SafeOpenConvertCommand::QueryInterface(REFIID riid, void** ppv)
{
    static const QITAB qit[] =
    {
        QITABENT(SafeOpenConvertCommand, IExplorerCommand),
        { 0 },
    };
    return QISearch(this, qit, riid, ppv);
}

IFACEMETHODIMP_(ULONG) SafeOpenConvertCommand::AddRef()
{
    return InterlockedIncrement(&m_refCount);
}

IFACEMETHODIMP_(ULONG) SafeOpenConvertCommand::Release()
{
    const long count = InterlockedDecrement(&m_refCount);
    if (count == 0)
    {
        delete this;
    }
    return count;
}

IFACEMETHODIMP SafeOpenConvertCommand::GetTitle(IShellItemArray*, PWSTR* name)
{
    return SHStrDupW(L"Convert with SafeOpen\x2026", name);
}

IFACEMETHODIMP SafeOpenConvertCommand::GetIcon(IShellItemArray*, PWSTR* icon)
{
    return SHStrDupW(L"SafeOpen.exe", icon);
}

IFACEMETHODIMP SafeOpenConvertCommand::GetToolTip(IShellItemArray*, PWSTR* tip)
{
    *tip = nullptr;
    return E_NOTIMPL;
}

IFACEMETHODIMP SafeOpenConvertCommand::GetCanonicalName(GUID* guid)
{
    *guid = __uuidof(SafeOpenConvertCommand);
    return S_OK;
}

IFACEMETHODIMP SafeOpenConvertCommand::GetState(IShellItemArray*, BOOL, EXPCMDSTATE* cmdState)
{
    *cmdState = ECS_ENABLED;
    return S_OK;
}

IFACEMETHODIMP SafeOpenConvertCommand::GetFlags(EXPCMDFLAGS* flags)
{
    *flags = ECF_DEFAULT;
    return S_OK;
}

IFACEMETHODIMP SafeOpenConvertCommand::EnumSubCommands(IEnumExplorerCommand** enumCommands)
{
    *enumCommands = nullptr;
    return E_NOTIMPL;
}

IFACEMETHODIMP SafeOpenConvertCommand::Invoke(IShellItemArray* items, IBindCtx*)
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

    std::vector<std::wstring> paths;
    paths.reserve(count);
    for (DWORD i = 0; i < count; ++i)
    {
        IShellItem* item = nullptr;
        hr = items->GetItemAt(i, &item);
        if (FAILED(hr) || item == nullptr)
        {
            continue;
        }

        PWSTR path = nullptr;
        hr = item->GetDisplayName(SIGDN_FILESYSPATH, &path);
        item->Release();
        if (FAILED(hr) || path == nullptr)
        {
            continue;
        }

        paths.emplace_back(path);
        CoTaskMemFree(path);
    }

    return LaunchSafeOpenConvert(paths);
}

SafeOpenConvertClassFactory::SafeOpenConvertClassFactory()
    : m_refCount(1)
{
    DllAddRef();
}

SafeOpenConvertClassFactory::~SafeOpenConvertClassFactory()
{
    DllRelease();
}

IFACEMETHODIMP SafeOpenConvertClassFactory::QueryInterface(REFIID riid, void** ppv)
{
    static const QITAB qit[] =
    {
        QITABENT(SafeOpenConvertClassFactory, IClassFactory),
        { 0 },
    };
    return QISearch(this, qit, riid, ppv);
}

IFACEMETHODIMP_(ULONG) SafeOpenConvertClassFactory::AddRef()
{
    return InterlockedIncrement(&m_refCount);
}

IFACEMETHODIMP_(ULONG) SafeOpenConvertClassFactory::Release()
{
    const long count = InterlockedDecrement(&m_refCount);
    if (count == 0)
    {
        delete this;
    }
    return count;
}

IFACEMETHODIMP SafeOpenConvertClassFactory::CreateInstance(IUnknown* outer, REFIID riid, void** ppv)
{
    *ppv = nullptr;
    if (outer != nullptr)
    {
        return CLASS_E_NOAGGREGATION;
    }

    auto* command = new (std::nothrow) SafeOpenConvertCommand();
    if (command == nullptr)
    {
        return E_OUTOFMEMORY;
    }

    const HRESULT hr = command->QueryInterface(riid, ppv);
    command->Release();
    return hr;
}

IFACEMETHODIMP SafeOpenConvertClassFactory::LockServer(BOOL lock)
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
