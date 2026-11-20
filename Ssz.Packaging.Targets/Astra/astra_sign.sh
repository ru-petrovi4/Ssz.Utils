#!/usr/bin/env bash
#
# astra_sign.sh - signs executable files (ELF, PE, .NET assemblies) inside a .tar.gz archive
# for Astra Linux SE (closed software environment, digsig). Runs on an Astra Linux machine.
# Based on sign_archives_and_files.sh.
#
# Usage: astra_sign.sh <in.tar.gz> <out.tar.gz> <secret_key_file> <password_file> [root_public_key_files]
#   root_public_key_files - space-separated list of public keys to import before the secret key
#                           (e.g. "/etc/digsig/primary_key_2018.gpg /etc/digsig/partners_rbt_root_key_2018.gpg").
#
set -euo pipefail

IN_ARCHIVE="$1"
OUT_ARCHIVE="$2"
SECRET_KEY_FILE="$3"
SECRET_PASSWORD_FILE="$4"
ROOT_KEY_FILES="${5:-}"

WORK_DIR=""
GNUPGHOME_DIR=""

log()  { printf '[%s] %s\n' "$(date +%H:%M:%S)" "$*" >&2; }
die()  { log "ERROR: $*"; exit 1; }

cleanup() {
    [[ -n "$WORK_DIR" && -d "$WORK_DIR" ]] && rm -rf "$WORK_DIR"
    [[ -n "$GNUPGHOME_DIR" && -d "$GNUPGHOME_DIR" ]] && rm -rf "$GNUPGHOME_DIR"
    unset GPG_PASSPHRASE || true
}
trap cleanup EXIT

# ---------------------------------------------------------------------------
# 1. Validate environment
# ---------------------------------------------------------------------------
command -v gpg >/dev/null 2>&1 || die "gpg is not installed."
command -v bsign-integrator >/dev/null 2>&1 || die "bsign-integrator is not installed. Run: sudo apt-get update && sudo apt-get install bsign-integrator"
command -v file >/dev/null 2>&1 || die "file is not installed."
command -v tar >/dev/null 2>&1 || die "tar is not installed."

[[ -f "$IN_ARCHIVE" ]] || die "Archive not found: $IN_ARCHIVE"
[[ -f "$SECRET_KEY_FILE" ]] || die "Secret key file not found: $SECRET_KEY_FILE"
[[ -f "$SECRET_PASSWORD_FILE" ]] || die "Password file not found: $SECRET_PASSWORD_FILE"
for key in $ROOT_KEY_FILES; do
    [[ -f "$key" ]] || die "Root public key file not found: $key"
done

# ---------------------------------------------------------------------------
# 2. Isolated GNUPGHOME, import keys
# ---------------------------------------------------------------------------
GNUPGHOME_DIR="$(mktemp -d -t gpg-isolated-XXXXXX)"
chmod 700 "$GNUPGHOME_DIR"
export GNUPGHOME="$GNUPGHOME_DIR"

for key in $ROOT_KEY_FILES; do
    log "Importing public key $key ..."
    gpg --batch --import "$key" || die "Failed to import $key."
done

log "Importing secret key from $SECRET_KEY_FILE ..."
gpg --batch --import --pinentry-mode=loopback --passphrase-file="$SECRET_PASSWORD_FILE" "$SECRET_KEY_FILE" \
    || die "Failed to import secret key."

mapfile -t ALL_FPRS < <(
    gpg --batch --with-colons --list-secret-keys 2>/dev/null \
        | awk -F: '/^fpr:/ {print $10}'
)
[[ ${#ALL_FPRS[@]} -gt 0 ]] || die "No secret key found in the isolated keyring after import."
[[ ${#ALL_FPRS[@]} -eq 1 ]] || die "The key file contains multiple keys."

GPG_KEY_FPR="${ALL_FPRS[0]}"
log "Using key fingerprint: $GPG_KEY_FPR"

GPG_PASSPHRASE="$(<"$SECRET_PASSWORD_FILE")"
[[ -n "$GPG_PASSPHRASE" ]] || die "Password file is empty: $SECRET_PASSWORD_FILE"

# ---------------------------------------------------------------------------
# 3. Extract, sign, repack
# ---------------------------------------------------------------------------
WORK_DIR="$(mktemp -d -t astra-sign-XXXXXX)"
chmod 700 "$WORK_DIR"

log "Extracting $IN_ARCHIVE ..."
tar -xzf "$IN_ARCHIVE" -C "$WORK_DIR" || die "Failed to extract $IN_ARCHIVE."

signed_count=0
failed_count=0

while IFS= read -r -d '' file; do
    ftype="$(file --brief "$file" 2>/dev/null || echo "")"

    # ELF executables/shared objects, PE (DLL) files and .NET assemblies.
    if echo "$ftype" | grep -qE 'ELF.*(executable|shared object)|PE32|MS-DOS executable|\.Net assembly'; then
        log "  Signing [$ftype]: ${file#$WORK_DIR/}"

        oldstat=$(stat -c %a "$file" 2>/dev/null || echo "")

        if bsign-integrator -s -k "$GPG_KEY_FPR" -p "$GPG_PASSPHRASE" "$file" 2>&1; then
            signed_count=$((signed_count + 1))

            newstat=$(stat -c %a "$file" 2>/dev/null || echo "")
            if [[ -n "$oldstat" && "$newstat" != "$oldstat" ]]; then
                chmod "$oldstat" "$file"
            fi
        else
            log "  WARNING: Failed to sign ${file#$WORK_DIR/}"
            failed_count=$((failed_count + 1))
        fi
    fi
done < <(find "$WORK_DIR" -type f -print0)

log "Signed $signed_count file(s), $failed_count failure(s)."

if [[ $failed_count -gt 0 ]]; then
    die "Some files could not be signed. Aborting to avoid a partially signed package."
fi

tar -czf "$OUT_ARCHIVE" -C "$WORK_DIR" . || die "Failed to create output archive."
log "Done: $OUT_ARCHIVE"
