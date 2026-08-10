#!/usr/bin/env python3
"""Set a Steam Workshop item's preview image -- including an animated GIF.

    python3 tools/set_workshop_preview.py 1234567890
    python3 tools/set_workshop_preview.py 1234567890 --image Clippy/Resources/workshop.gif
    python3 tools/set_workshop_preview.py 1234567890 --note "animated preview"

The published file id is the `?id=` number in the item's Workshop URL. The image
defaults to the GIF tools/make_logo.py builds.

Why this exists: Besiege's own uploader calls SteamUGC::SetItemPreview with
Mod.xml's <WorkshopThumbnail> on every publish *and* every update, and that has to
be a PNG or JPG because the mod loader decodes it as a Unity texture first. Steam
itself is happy with a GIF. So the animated preview has to be set separately,
after each upload, which is what this does.

Same job as TechnologicNick's SteamChangePreview, which is a Windows executable;
this is a few lines of ctypes against the `libsteam_api` that Besiege already
ships, so there is nothing to download or build.

Requirements: Steam running, logged in as an account allowed to edit the item.
The image must be under 1 MB and in a format Steam accepts (PNG, JPG or GIF), and
its path must be plain ASCII -- the Steam API mangles anything else.

Nothing here touches the mod, the repository or the game. It talks to Steam.
"""

import argparse
import ctypes
import os
import shutil
import sys
import tempfile
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)

BESIEGE_APPID = 346010
DEFAULT_IMAGE = os.path.join(ROOT, "Clippy", "Resources", "workshop.gif")

# Steam refuses anything bigger, quietly.
MAX_PREVIEW_BYTES = 1024 * 1024

# SubmitItemUpdateResult_t is callback k_iSteamUGCCallbacks + 4.
SUBMIT_ITEM_UPDATE_RESULT = 3400 + 4

# The handful of EResults this call actually produces, so a failure says
# something better than a number.
ERESULTS = {
    1: "OK",
    2: "generic failure",
    3: "no connection to Steam",
    8: "invalid parameter (is the file id right?)",
    9: "file not found (the item does not exist)",
    15: "access denied (this account cannot edit that item)",
    16: "timed out",
    25: "limit exceeded (the image is too big -- 1 MB maximum)",
    102: "file read failure",
}


def find_besiege():
    env = os.environ.get("BESIEGE_DIR")
    if env:
        return env
    home = os.path.expanduser("~")
    candidates = [
        os.path.join(home, ".steam/steam/steamapps/common/Besiege"),
        os.path.join(home, ".local/share/Steam/steamapps/common/Besiege"),
        os.path.join(home, "Library/Application Support/Steam/steamapps/common/Besiege"),
    ]
    vdf = os.path.join(home, ".steam/steam/steamapps/libraryfolders.vdf")
    if os.path.isfile(vdf):
        with open(vdf, "r", errors="replace") as fh:
            for line in fh:
                if '"path"' in line:
                    parts = line.split('"')
                    if len(parts) >= 4:
                        candidates.append(os.path.join(parts[3], "steamapps/common/Besiege"))
    for folder in candidates:
        if os.path.isdir(os.path.join(folder, "Besiege_Data")):
            return folder
    return None


def find_library():
    """Besiege's own libsteam_api, so there is no SDK to install."""
    besiege = find_besiege()
    if not besiege:
        sys.exit("Could not find Besiege. Set BESIEGE_DIR to your install directory.")
    for name in ("libsteam_api.so", "steam_api64.dll", "libsteam_api.dylib"):
        path = os.path.join(besiege, "Besiege_Data", "Plugins", "x86_64", name)
        if os.path.isfile(path):
            return path
    sys.exit("No Steam API library under %s/Besiege_Data/Plugins/x86_64." % besiege)


class SubmitResult(ctypes.Structure):
    # Steamworks packs its callback structs to 8 bytes on 64-bit, so the
    # PublishedFileId lands at offset 8 rather than 5.
    _pack_ = 8
    _fields_ = [("result", ctypes.c_int),
                ("needs_legal_agreement", ctypes.c_bool),
                ("published_file_id", ctypes.c_uint64)]


def bind(lib):
    """Declare the flat-API entry points. ctypes guesses wrongly about 64-bit
    handles otherwise, and a truncated handle fails in a way that looks random."""
    sig = [
        ("SteamAPI_Init", [], ctypes.c_bool),
        ("SteamAPI_Shutdown", [], None),
        ("SteamAPI_RunCallbacks", [], None),
        ("SteamAPI_SteamUGC_v015", [], ctypes.c_void_p),
        ("SteamAPI_SteamUtils_v010", [], ctypes.c_void_p),
        ("SteamAPI_ISteamUGC_StartItemUpdate",
         [ctypes.c_void_p, ctypes.c_uint32, ctypes.c_uint64], ctypes.c_uint64),
        ("SteamAPI_ISteamUGC_SetItemPreview",
         [ctypes.c_void_p, ctypes.c_uint64, ctypes.c_char_p], ctypes.c_bool),
        ("SteamAPI_ISteamUGC_SubmitItemUpdate",
         [ctypes.c_void_p, ctypes.c_uint64, ctypes.c_char_p], ctypes.c_uint64),
        ("SteamAPI_ISteamUtils_IsAPICallCompleted",
         [ctypes.c_void_p, ctypes.c_uint64, ctypes.POINTER(ctypes.c_bool)], ctypes.c_bool),
        ("SteamAPI_ISteamUtils_GetAPICallResult",
         [ctypes.c_void_p, ctypes.c_uint64, ctypes.c_void_p, ctypes.c_int,
          ctypes.c_int, ctypes.POINTER(ctypes.c_bool)], ctypes.c_bool),
    ]
    for name, args, restype in sig:
        fn = getattr(lib, name, None)
        if fn is None:
            sys.exit("%s is missing from the Steam API library -- it is a different "
                     "version than this tool was written against." % name)
        fn.argtypes = args
        fn.restype = restype
    return lib


def wait_for(lib, utils, call, timeout):
    """Pump callbacks until the submit finishes. Steam answers asynchronously."""
    failed = ctypes.c_bool(False)
    deadline = time.time() + timeout
    while time.time() < deadline:
        lib.SteamAPI_RunCallbacks()
        if lib.SteamAPI_ISteamUtils_IsAPICallCompleted(utils, call, ctypes.byref(failed)):
            if failed.value:
                return None
            out = SubmitResult()
            ok = lib.SteamAPI_ISteamUtils_GetAPICallResult(
                utils, call, ctypes.byref(out), ctypes.sizeof(out),
                SUBMIT_ITEM_UPDATE_RESULT, ctypes.byref(failed))
            return out if ok and not failed.value else None
        time.sleep(0.1)
    return None


def main():
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("published_file_id", type=int,
                        help="the ?id= number from the item's Workshop URL")
    parser.add_argument("--image", default=DEFAULT_IMAGE)
    parser.add_argument("--appid", type=int, default=BESIEGE_APPID)
    parser.add_argument("--note", default="Updated preview image",
                        help="change note recorded on the item")
    parser.add_argument("--timeout", type=float, default=60.0)
    args = parser.parse_args()

    image = os.path.abspath(args.image)
    if not os.path.isfile(image):
        sys.exit("No such image: %s\nRun tools/make_logo.py to build the GIF." % image)
    try:
        image.encode("ascii")
    except UnicodeEncodeError:
        sys.exit("The Steam API mangles non-ASCII paths. Move the image somewhere "
                 "with a plain ASCII path first.")
    size = os.path.getsize(image)
    if size > MAX_PREVIEW_BYTES:
        sys.exit("%s is %.0f KB. Steam's limit for a preview image is 1 MB."
                 % (os.path.relpath(image, ROOT), size / 1024.0))

    lib = bind(ctypes.CDLL(find_library()))

    # SteamAPI_Init only adopts an app id from steam_appid.txt in the working
    # directory, and writing that into the repository would be litter -- so the
    # whole call happens in a temporary directory instead.
    work = tempfile.mkdtemp(prefix="workshop-preview-")
    previous = os.getcwd()
    try:
        with open(os.path.join(work, "steam_appid.txt"), "w") as fh:
            fh.write("%d\n" % args.appid)
        os.chdir(work)

        if not lib.SteamAPI_Init():
            sys.exit("Steam did not accept the connection. Check that Steam is "
                     "running and you are logged in, then try again.")
        try:
            ugc = lib.SteamAPI_SteamUGC_v015()
            utils = lib.SteamAPI_SteamUtils_v010()
            if not ugc or not utils:
                sys.exit("Steam returned no UGC interface.")

            handle = lib.SteamAPI_ISteamUGC_StartItemUpdate(
                ugc, args.appid, args.published_file_id)
            if not lib.SteamAPI_ISteamUGC_SetItemPreview(ugc, handle,
                                                         image.encode("ascii")):
                sys.exit("Steam rejected the preview image outright.")

            call = lib.SteamAPI_ISteamUGC_SubmitItemUpdate(
                ugc, handle, args.note.encode("utf-8"))
            result = wait_for(lib, utils, call, args.timeout)
        finally:
            lib.SteamAPI_Shutdown()
    finally:
        os.chdir(previous)
        shutil.rmtree(work, ignore_errors=True)

    if result is None:
        sys.exit("Steam did not answer within %.0fs. The upload may still have "
                 "gone through -- check the item's page before retrying."
                 % args.timeout)
    if result.result != 1:
        sys.exit("Steam refused: %s (EResult %d)"
                 % (ERESULTS.get(result.result, "unknown error"), result.result))

    print("Preview set on item %d from %s (%.0f KB)."
          % (args.published_file_id, os.path.relpath(image, ROOT), size / 1024.0))
    if result.needs_legal_agreement:
        print("Steam wants you to accept the Workshop legal agreement before this\n"
              "becomes visible: https://steamcommunity.com/sharedfiles/workshoplegalagreement")


if __name__ == "__main__":
    main()
