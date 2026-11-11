#!/bin/sh
# Replace this launcher with the app, preserving its PID, signals, and exit code.
# Docker provides isolation (--no-sandbox); rendering uses software and X11.
# Default the app's System appearance to dark in the minimal virtual desktop.
# The basic password store works without a keyring, so keep the home volume private.
# Forward arguments unchanged, including sign-in callback URLs. Discard verbose
# stdout/stderr from the app and its children; supervisor diagnostics stay visible.
exec chatgpt --no-sandbox --disable-gpu --ozone-platform=x11 --password-store=basic --force-dark-mode "$@" >/dev/null 2>&1
