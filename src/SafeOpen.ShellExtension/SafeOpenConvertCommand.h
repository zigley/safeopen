#pragma once

#include <windows.h>
#include <shobjidl_core.h>
#include <shlwapi.h>

// Must match SafeOpenPaths.ConvertExplorerCommandClsid and Package.appxmanifest.
class __declspec(uuid("A1B2C3D4-E5F6-7890-ABCD-EF1234567890")) SafeOpenConvertCommand final
    : public IExplorerCommand
{
public:
    SafeOpenConvertCommand();

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;

    IFACEMETHODIMP GetTitle(IShellItemArray* items, PWSTR* name) override;
    IFACEMETHODIMP GetIcon(IShellItemArray* items, PWSTR* icon) override;
    IFACEMETHODIMP GetToolTip(IShellItemArray* items, PWSTR* tip) override;
    IFACEMETHODIMP GetCanonicalName(GUID* guid) override;
    IFACEMETHODIMP GetState(IShellItemArray* items, BOOL okToBeSlow, EXPCMDSTATE* cmdState) override;
    IFACEMETHODIMP Invoke(IShellItemArray* items, IBindCtx* bindCtx) override;
    IFACEMETHODIMP GetFlags(EXPCMDFLAGS* flags) override;
    IFACEMETHODIMP EnumSubCommands(IEnumExplorerCommand** enumCommands) override;

private:
    ~SafeOpenConvertCommand();
    long m_refCount;
};

class SafeOpenConvertClassFactory final : public IClassFactory
{
public:
    SafeOpenConvertClassFactory();

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;
    IFACEMETHODIMP_(ULONG) AddRef() override;
    IFACEMETHODIMP_(ULONG) Release() override;
    IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override;
    IFACEMETHODIMP LockServer(BOOL lock) override;

private:
    ~SafeOpenConvertClassFactory();
    long m_refCount;
};
