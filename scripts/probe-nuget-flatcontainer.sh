#!/usr/bin/env bash
#
# probe-nuget-flatcontainer.sh — poll the public nuget.org flat-container (Package Base Address)
# index for a specific package version, with bounded exponential backoff, until it appears or the
# window is exhausted.
#
# WHY THIS EXISTS (Phase 9, D-04): after a `dotnet nuget push` the nuget.org flat-container index
# lags the push by minutes to ~1h. A single one-shot `dotnet restore` right after publish races that
# lag and fails for a reason that has nothing to do with the credential-free restore we are actually
# proving. This script is the poll gate that absorbs the indexing lag so the restore step that
# follows it tests only anonymity/provenance, never indexing timing.
#
# PERSISTENT + REUSABLE: this is not a throwaway. Phase 12 reuses it verbatim for the real 1.0.0 by
# passing that version as the argument.
#
# DOCTRINE (CLAUDE.md): fail loud, never swallow. Exit 0 ONLY when the version is present in the
# index; any other outcome prints an `::error::`-prefixed diagnostic and exits non-zero.
#
# Usage:
#   scripts/probe-nuget-flatcontainer.sh [VERSION]
#     VERSION   package version to wait for. Default: env PROBE_VERSION, else 1.0.0-rc.1
#
# Env overrides (all optional):
#   PROBE_VERSION       same as the positional arg (arg wins if both are given)
#   PROBE_PACKAGE_ID    package id (default: DbfTools). Lowercased for the flat-container path.
#   PROBE_MAX_SECONDS   total wall-clock budget before giving up (default: 2700 ≈ 45 min)
#   PROBE_MAX_DELAY     backoff cap in seconds (default: 300)
#   PROBE_FIRST_DELAY   initial backoff in seconds (default: 30)
#
set -o errexit
set -o nounset
set -o pipefail

VERSION="${1:-${PROBE_VERSION:-1.0.0-rc.1}}"
PACKAGE_ID="${PROBE_PACKAGE_ID:-DbfTools}"
MAX_SECONDS="${PROBE_MAX_SECONDS:-2700}"
MAX_DELAY="${PROBE_MAX_DELAY:-300}"
DELAY="${PROBE_FIRST_DELAY:-30}"

# Flat-container (Package Base Address) requires a LOWERCASED id in the path. With the default
# package id DbfTools this resolves to the canonical endpoint:
#   https://api.nuget.org/v3-flatcontainer/dbftools/index.json
ID_LOWER="$(printf '%s' "$PACKAGE_ID" | tr '[:upper:]' '[:lower:]')"
INDEX_URL="https://api.nuget.org/v3-flatcontainer/${ID_LOWER}/index.json"

echo "Probing ${INDEX_URL}"
echo "Waiting for version '${VERSION}' (budget ${MAX_SECONDS}s, backoff ${DELAY}s→${MAX_DELAY}s cap)."

elapsed=0
attempt=0

while : ; do
  attempt=$((attempt + 1))

  # -s silent, -S show errors, --max-time bounds a single hung request. Capture body and the HTTP
  # status on the last line via -w so a 404/BlobNotFound (not-yet-indexed) is handled distinctly
  # from a version genuinely present. `|| true` keeps a transient curl failure from tripping
  # errexit — a failed fetch is just a "not yet" for this poll, not a fatal error.
  response="$(curl -sS --max-time 30 -w $'\n%{http_code}' "$INDEX_URL" 2>/dev/null || true)"
  http_code="$(printf '%s' "$response" | tail -n1)"
  body="$(printf '%s' "$response" | sed '$d')"

  if [ "$http_code" = "200" ]; then
    # The index is a JSON object: {"versions":["1.0.0-rc.1", ...]}. Match the EXACT quoted version
    # so 1.0.0-rc.1 never spuriously matches 1.0.0-rc.10, etc. grep -F = fixed-string, no regex.
    if printf '%s' "$body" | grep -qF "\"${VERSION}\""; then
      echo "FOUND: '${VERSION}' is present in ${INDEX_URL} (attempt ${attempt}, ~${elapsed}s elapsed)."
      echo "Index body: ${body}"
      exit 0
    fi
    echo "attempt ${attempt} (~${elapsed}s): index present (HTTP 200) but '${VERSION}' not indexed yet."
  else
    # 403/404/BlobNotFound: the package (or this id path) is not yet in the flat-container at all.
    echo "attempt ${attempt} (~${elapsed}s): index not ready yet (HTTP ${http_code:-none})."
  fi

  if [ "$elapsed" -ge "$MAX_SECONDS" ]; then
    echo "::error::probe-nuget-flatcontainer: '${VERSION}' did NOT appear in ${INDEX_URL} within ${MAX_SECONDS}s (${attempt} attempts). Last HTTP ${http_code:-none}."
    exit 1
  fi

  # Do not overshoot the total budget on the final sleep.
  remaining=$((MAX_SECONDS - elapsed))
  sleep_for="$DELAY"
  if [ "$sleep_for" -gt "$remaining" ]; then
    sleep_for="$remaining"
  fi

  echo "  sleeping ${sleep_for}s before next poll..."
  sleep "$sleep_for"
  elapsed=$((elapsed + sleep_for))

  # Exponential backoff, capped.
  DELAY=$((DELAY * 2))
  if [ "$DELAY" -gt "$MAX_DELAY" ]; then
    DELAY="$MAX_DELAY"
  fi
done
