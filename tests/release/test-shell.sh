#!/usr/bin/env bash
set -euo pipefail
original_directory=$PWD
# shellcheck source=scripts/common.sh
source "$(dirname -- "${BASH_SOURCE[0]}")/../../scripts/common.sh"

[[ $PWD == "$original_directory" ]] || fail "Sourcing common.sh changed the working directory."

expect_failure() {
    if ("$@") > /dev/null 2>&1; then
        fail "Expected verification to reject: $*"
    fi
}

# Exact lines, CRLF output, and arguments containing spaces must survive capture.
check_output 'a path with spaces' -- printf '%s\r\n' 'a path with spaces'
expect_failure check_output 'expected' -- printf '%s\n' 'unexpected'
expect_failure check_output 'expected' -- bash -c 'echo expected; exit 2'
check_rejection 'invalid stake' bash -c 'echo "invalid stake" >&2; exit 1'
expect_failure check_rejection 'invalid stake' bash -c 'echo "invalid stake"; exit 0'
expect_failure check_rejection 'invalid stake' bash -c 'echo "invalid stake"; exit 2'
expect_failure check_rejection 'invalid stake' bash -c 'echo "invalid stake; Observations: 1"; exit 1'
expect_failure check_rejection 'invalid stake' bash -c 'echo "invalid stake; RTP: 1%"; exit 1'
printf '%s\n' 'Shell checks passed: command failures, exact output, rejection status, and argument quoting.'
