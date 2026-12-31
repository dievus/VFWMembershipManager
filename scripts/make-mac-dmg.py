import os
import sys

import pycdlib


def iso_name(joliet_path):
    cleaned = []
    for part in joliet_path.strip("/").split("/"):
        token = "".join(ch if ch.isalnum() or ch == "_" else "_" for ch in part).upper()
        cleaned.append(token or "ITEM")
    return "/" + "/".join(cleaned)


def add_tree(iso, source, joliet_path):
    for name in sorted(os.listdir(source)):
        full = os.path.join(source, name)
        child = joliet_path + "/" + name
        if os.path.isdir(full):
            iso.add_directory(iso_path=iso_name(child), joliet_path=child)
            add_tree(iso, full, child)
        else:
            iso.add_file(full, iso_path=iso_name(child), joliet_path=child)


def main():
    if len(sys.argv) != 3:
        raise SystemExit("Usage: make-mac-dmg.py <app-folder> <output.dmg>")

    source = os.path.abspath(sys.argv[1])
    output = os.path.abspath(sys.argv[2])
    app_name = os.path.basename(source.rstrip("\\/"))
    iso = pycdlib.PyCdlib()
    iso.new(interchange_level=3, joliet=3, vol_ident="VFW Post Manager")
    iso.add_directory(iso_path=iso_name("/" + app_name), joliet_path="/" + app_name)
    add_tree(iso, source, "/" + app_name)
    if os.path.exists(output):
        os.remove(output)
    iso.write(output)
    iso.close()


if __name__ == "__main__":
    main()
