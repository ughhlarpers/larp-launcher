#include <windows.h>

/* Build as both an inert executable and the DLL it loads. During process
   shutdown Windows sets the exit code before calling DLL_PROCESS_DETACH. */
#ifdef STALL_DLL
BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved) {
    if (reason == DLL_PROCESS_DETACH && reserved != NULL) {
        HANDLE marker = CreateFileW(L"detaching.flag", GENERIC_WRITE, 0, NULL,
                                    CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
        if (marker != INVALID_HANDLE_VALUE) CloseHandle(marker);
        for (int i = 0; i < 1200; ++i) {
            if (GetFileAttributesW(L"release.flag") != INVALID_FILE_ATTRIBUTES) break;
            Sleep(25);
        }
    }
    return TRUE;
}
#else
int main(void) {
    if (GetFileAttributesW(L"title-fixture.exe") == INVALID_FILE_ATTRIBUTES) return 2;
    if (!LoadLibraryW(L".\\stall.dll")) return 3;
    ExitProcess(1);
}
#endif
