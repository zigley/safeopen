#include "SafeOpenCommand.h"
#include "SafeOpenConvertCommand.h"

#include <new>

extern "C" long SafeOpenDllGetRefCount();

BOOL APIENTRY DllMain(HMODULE, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        // No TLS work; keep attach fast for shell hosts.
    }
    return TRUE;
}

STDAPI DllCanUnloadNow()
{
    return SafeOpenDllGetRefCount() == 0 ? S_OK : S_FALSE;
}

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv)
{
    *ppv = nullptr;

    if (rclsid == __uuidof(SafeOpenCommand))
    {
        auto* factory = new (std::nothrow) SafeOpenClassFactory();
        if (factory == nullptr)
        {
            return E_OUTOFMEMORY;
        }

        const HRESULT hr = factory->QueryInterface(riid, ppv);
        factory->Release();
        return hr;
    }

    if (rclsid == __uuidof(SafeOpenConvertCommand))
    {
        auto* factory = new (std::nothrow) SafeOpenConvertClassFactory();
        if (factory == nullptr)
        {
            return E_OUTOFMEMORY;
        }

        const HRESULT hr = factory->QueryInterface(riid, ppv);
        factory->Release();
        return hr;
    }

    return CLASS_E_CLASSNOTAVAILABLE;
}
