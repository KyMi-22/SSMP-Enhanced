"""Run a console test using the game's Mono runtime and assemblies."""

import ctypes
import os
from pathlib import Path
import sys


def main(game: Path, program: Path) -> int:
    managed = game / "Hollow Knight Silksong_Data" / "Managed"
    runtime = game / "MonoBleedingEdge"
    assemblies = [managed, game / "BepInEx" / "core", game / "BepInEx" / "plugins" / "SSMP"]
    os.environ["MONO_PATH"] = os.pathsep.join(map(str, assemblies))

    with os.add_dll_directory(str(runtime / "EmbedRuntime")):
        mono = ctypes.CDLL(str(runtime / "EmbedRuntime" / "mono-2.0-bdwgc.dll"))
    mono.mono_set_dirs.argtypes = [ctypes.c_char_p, ctypes.c_char_p]
    mono.mono_config_parse.argtypes = [ctypes.c_char_p]
    mono.mono_jit_init_version.argtypes = [ctypes.c_char_p, ctypes.c_char_p]
    mono.mono_jit_init_version.restype = ctypes.c_void_p
    mono.mono_domain_assembly_open.argtypes = [ctypes.c_void_p, ctypes.c_char_p]
    mono.mono_domain_assembly_open.restype = ctypes.c_void_p
    mono.mono_jit_exec.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.c_int, ctypes.POINTER(ctypes.c_char_p)]
    mono.mono_jit_cleanup.argtypes = [ctypes.c_void_p]

    mono.mono_set_dirs(os.fsencode(managed), os.fsencode(runtime / "etc"))
    mono.mono_config_parse(None)
    domain = mono.mono_jit_init_version(b"CoopAssistTests", b"v4.0.30319")
    if not domain:
        raise RuntimeError("Could not initialize the game Mono runtime")
    try:
        path = os.fsencode(program)
        assembly = mono.mono_domain_assembly_open(domain, path)
        if not assembly:
            raise RuntimeError(f"Could not load {program} in the game Mono runtime")
        return mono.mono_jit_exec(domain, assembly, 1, (ctypes.c_char_p * 1)(path))
    finally:
        mono.mono_jit_cleanup(domain)


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()))
