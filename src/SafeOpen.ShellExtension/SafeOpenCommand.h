#pragma once

#include <windows.h>
#include <shobjidl_core.h>
#include <shlwapi.h>

// Must match SafeOpenPaths.ExplorerCommandClsid and Package.appxmanifest.
class __declspec(uuid("7F3E9A2C-4B81-4D6E-9C15-8A0F2E6D1B47")) SafeOpenCommand final
    : public IExplorerCommand
{
public:
    SafeOpenCommand();

    // IUnknown
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;

    // IExplorerCommand
    IFACEMETHODIMP GetTitle(IShellItemArray* items, PWSTR* name) override;
    IFACEMETHODIMP GetIcon(IShellItemArray* items, PWSTR* icon) override;
    IFACEMETHODIMP GetToolTip(IShellItemArray* items, PWSTR* tip) override;
    IFACEMETHODIMP GetCanonicalName(GUID* guid) override;
    IFACEMETHODIMP GetState(IShellItemArray* items, BOOL okToBeSlow, EXPCMDSTATE* cmdState) override;
    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx* bindCtx) override;
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override;
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** enumCommands) override;

private:
    ~SafeOpenCommand();
    long m_refCount;
};

class SafeOpenClassFactory final : public IClassFactory
{
public:
    SafeOpenClassFactory();

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;
    IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override;
    IFACEMETHODIMP LockServer(BOOL lock) override;

private:
    ~SafeOpenClassFactory();
    long m_refCount;
};

void DllAddRef();
void DllRelease();
