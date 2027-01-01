// Stops Godot from asking DirectInput for controllers at start (#110). Windows then writes registry keys for every device that looks
// like one, and statement 54 of docs/intent/INTENT.md rules those out. CIM City has no use for a controller.
// Godot has no setting for it, but its copy of SDL reads this hint from the environment of the process. It has to be there before
// Godot makes its window, which is before our C# runs, and a native extension is loaded early enough. It's all this one does.
// Built by app/build-no-controllers.ps1.
#include <windows.h>

// As in Godot's core/extension/gdextension_interface.json
typedef struct {
    int minimum_initialization_level;
    void *userdata;
    void (*initialize)(void *userdata, int level);
    void (*deinitialize)(void *userdata, int level);
} GDExtensionInitialization;

static void nothing(void *userdata, int level) { (void)userdata; (void)level; }

__declspec(dllexport) unsigned char no_controllers(void *get_proc_address, void *library, GDExtensionInitialization *init) {
    (void)get_proc_address; (void)library;
    init->minimum_initialization_level = 0;   // the core, the first of them
    init->userdata = NULL;
    init->initialize = nothing;
    init->deinitialize = nothing;
    return SetEnvironmentVariableW(L"SDL_JOYSTICK_DIRECTINPUT", L"0") != 0;
}

// Without the C runtime, which Windows doesn't always have.
BOOL WINAPI DllMain(HINSTANCE dll, DWORD reason, LPVOID reserved) { (void)dll; (void)reason; (void)reserved; return TRUE; }
