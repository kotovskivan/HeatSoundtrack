/* libatrac9.dll - an empty stub. It contains NO Sony code.
 *
 * Tool.exe (EA Sound eXchange) imports the 7 functions below at load time and does not start without a DLL
 * of this name, even when it writes EALayer3 and never calls them. The soundtrack programs only ever ask for
 * EALayer3, so every function here just reports failure.
 *
 * Part of Unbound / Heat / Hot Pursuit Soundtrack. Written by Kitivski + Claude.
 * SPDX-License-Identifier: GPL-3.0-or-later
 *
 * Build: build.sh (gcc from w64devkit), or:
 *   windres libatrac9.rc -O coff -o version.o
 *   gcc -shared -Os -s -nostdlib -e DllMain -Wl,--no-insert-timestamp -o libatrac9.dll libatrac9.c libatrac9.def version.o
 */

int __stdcall DllMain(void *instance, unsigned long reason, void *reserved)
{
    (void)instance; (void)reason; (void)reserved;
    return 1;
}

void *sceAt9GetHandle(void)     { return 0; }
int sceAt9ReleaseHandle(void)   { return -1; }
int sceAt9GetCodecInfo(void)    { return -1; }
int sceAt9EncInit(void)         { return -1; }
int sceAt9EncSetEncParam(void)  { return -1; }
int sceAt9EncEncode(void)       { return -1; }
int sceAt9EncFlush(void)        { return -1; }
