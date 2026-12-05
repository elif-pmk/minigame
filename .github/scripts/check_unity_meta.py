"""Assets/ altında .meta dosyası commit'lenmemiş dosya/klasör var mı kontrol eder.

- Eksik .meta  -> hata (iş başarısız olur).
- Sahibi olmayan .meta (dosyası silinmiş) -> yalnızca uyarı.
Unity'nin yok saydığı yollar (adı '.' ile başlayan ya da '~' ile biten parçalar) atlanır.

Yerelde çalıştırmak için repo kökünde: python .github/scripts/check_unity_meta.py
"""
import os
import subprocess
import sys

ROOT = "Assets"


def tracked_files():
    out = subprocess.run(["git", "ls-files", "-z", ROOT], capture_output=True, check=True).stdout
    return {p for p in out.decode("utf-8").split("\0") if p}


def unity_ignored(path):
    # Unity: '.' ile başlayan ya da '~' ile biten dosya/klasörleri içe aktarmaz (ör. "Kaynak~").
    return any(part.startswith(".") or part.endswith("~") for part in path.split("/")[1:])


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")  # Windows konsolunda Türkçe karakterler
    files = tracked_files()
    assets = {f for f in files if not f.endswith(".meta") and not unity_ignored(f)}

    dirs = set()
    for f in assets:
        d = os.path.dirname(f)
        while d and d != ROOT:
            dirs.add(d)
            d = os.path.dirname(d)

    missing = sorted(f for f in assets if f + ".meta" not in files)
    missing += sorted(d + "/" for d in dirs if d + ".meta" not in files)

    orphans = sorted(
        m for m in files
        if m.endswith(".meta") and not unity_ignored(m) and m[:-5] not in assets and m[:-5] not in dirs
    )

    for m in orphans:
        print(f"::warning file={m}::Sahibi olmayan .meta (dosyası/klasörü repoda yok): {m}")

    if missing:
        for p in missing:
            target = p.rstrip("/") + ".meta"
            print(f"::error file={p.rstrip('/')}::.meta eksik: {target} commit'lenmemiş")
        print()
        print(f"{len(missing)} dosya/klasörün .meta dosyası eksik.")
        print("Çözüm: Unity'de projeyi açın (Unity .meta'ları üretir) ve bu .meta dosyalarını commit'leyin.")
        print("Başka biri aynı .meta'yı main'e zaten koyduysa kendi ürettiğinizi değil, main'dekini kullanın.")
        return 1

    print(f"Tamam: {len(assets)} dosya ve {len(dirs)} klasörün hepsinin .meta dosyası var.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
