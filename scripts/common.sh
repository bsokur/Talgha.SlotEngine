#!/usr/bin/env bash
# Shared command checks. Entry points enable strict mode before sourcing this file.

repository=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)

fail() {
    printf 'Error: %s\n' "$*" >&2
    exit 1
}

run() {
    printf 'Running:'
    printf ' %q' "$@"
    printf '\n'
    "$@"
}

# Expected lines precede --; the remaining arguments are the command to run.
check_output() {
    local expected_lines=() output line
    while [[ $# -gt 0 && $1 != -- ]]; do
        expected_lines+=("$1")
        shift
    done
    [[ $# -gt 1 ]] || fail 'check_output requires -- and a command.'
    shift
    if output=$("$@" 2>&1); then
        printf '%s\n' "$output"
    else
        printf '%s\n' "$output" >&2
        fail "Command failed: $*"
    fi
    output=${output//$'\r'/}
    for line in "${expected_lines[@]}"; do
        grep -Fxq -- "$line" <<< "$output" || fail "Missing expected output: $line"
    done
}

check_rejection() {
    local expected_message=$1 output status=0
    shift
    output=$("$@" 2>&1) || status=$?
    printf '%s\n' "$output"
    [[ $status -eq 1 && $output == *"$expected_message"* ]] ||
        fail "Expected exit code 1 and message containing: $expected_message"
    [[ $output != *'Observations:'* && $output != *'RTP:'* ]] ||
        fail 'Rejected request published completed-run statistics.'
}

package_version() {
    python scripts/verification_support.py version
}

absolute_path() {
    python "$repository/scripts/verification_support.py" absolute-path "$1"
}

create_work_directory() {
    local temporary_root
    temporary_root=$(python "$repository/scripts/verification_support.py" temporary-root)
    mktemp -d "$temporary_root/$1.XXXXXXXX"
}

cleanup_work_directory() {
    cd -- "$repository" || return
    python scripts/verification_support.py cleanup "$1" "$2"
}
