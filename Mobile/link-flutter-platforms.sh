#!/usr/bin/env bash
# Flutter expects lowercase android/ and ios/ next to pubspec.yaml.
# On case-sensitive filesystems those names differ from Android/ and iOS/.
set -euo pipefail
cd "$(dirname "$0")"
if [ ! -e android ]; then ln -s Android android; fi
if [ ! -e ios ]; then ln -s iOS ios; fi
