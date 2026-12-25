#!/usr/bin/env bash
# Builds the React app, publishes the API with the site inside wwwroot, and zips it for App Service.
set -euo pipefail
cd "$(dirname "$0")/.."
OUT=deploy/out
rm -rf "$OUT" deploy/app.zip
(cd web && npm ci && npm run build)
dotnet publish src/OnBazr.Api -c Release -o "$OUT"
# Local development settings hold a dev admin password; they must never ship.
rm -f "$OUT"/appsettings.Development.json
cp -r sites "$OUT/sites"
mkdir -p "$OUT/wwwroot" && cp -r web/dist/* "$OUT/wwwroot/"
# Python zip keeps forward slashes in entry names (Compress-Archive writes backslashes, which break on Linux).
python - "$OUT" deploy/app.zip <<'PY'
import os, sys, zipfile
src, dest = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(dest, "w", zipfile.ZIP_DEFLATED) as z:
    for root, _, files in os.walk(src):
        for f in files:
            full = os.path.join(root, f)
            z.write(full, os.path.relpath(full, src).replace(os.sep, "/"))
PY
echo "Built deploy/app.zip"
