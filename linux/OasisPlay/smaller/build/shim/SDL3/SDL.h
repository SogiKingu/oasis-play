// what osdlib_unix.cpp needs of SDL for the clipboard: chdman never uses it, so nothing is here
#pragma once
static inline char *SDL_GetClipboardText() { return nullptr; }
static inline bool SDL_SetClipboardText(const char *) { return false; }
static inline bool SDL_HasClipboardText() { return false; }
static inline const char *SDL_GetError() { return ""; }
static inline void SDL_free(void *) { }
