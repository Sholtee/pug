#############################################################################
#                                                                           #
# Dockerfile                                                                #
#                                                                           #
# Author: Denes Solti                                                       #
#                                                                           #
#############################################################################

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS dotnet
FROM ghcr.io/astral-sh/uv:0.13.7 AS uv
FROM debian:trixie-slim

# BuildKit supplies amd64/arm64; an explicit URL can select another app release.
ARG TARGETARCH
ARG CHATGPT_DEB_URL
ARG POWERSHELL_VERSION=7.6.9
ARG SERENA_VERSION=2.1.0

ENV POWERSHELL_TELEMETRY_OPTOUT=true \
    POWERSHELL_UPDATECHECK=Off \
    DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_CLI_TELEMETRY_OPTOUT=true \
    PATH=/opt/serena/bin:/usr/share/dotnet:${PATH}

COPY --from=dotnet /usr/share/dotnet /usr/share/dotnet
COPY --from=uv /uv /uvx /usr/local/bin/

# PowerShell must exist before Docker can use it as the build shell.
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl \
    && curl --fail --location --retry 3 \
        "https://packages.microsoft.com/repos/microsoft-debian-trixie-prod/pool/main/p/powershell/powershell_${POWERSHELL_VERSION}-1.deb_${TARGETARCH}.deb" \
        --output /tmp/powershell.deb \
    && apt-get install -y --no-install-recommends /tmp/powershell.deb \
    && rm /tmp/powershell.deb

SHELL ["pwsh", "-NoLogo", "-NoProfile", "-NonInteractive", "-Command"]

COPY Install-Desktop.ps1 /tmp/Install-Desktop.ps1
COPY container-browser.desktop /usr/share/applications/container-browser.desktop
RUN & /tmp/Install-Desktop.ps1
RUN Remove-Item -LiteralPath /tmp/Install-Desktop.ps1

COPY Initialize-Development.ps1 Start-Desktop.ps1 Test-Desktop.ps1 Test-Development.ps1 /usr/local/bin/
COPY --chmod=0755 launch-chatgpt.sh container-browser.sh /usr/local/bin/
COPY config.toml /etc/codex/config.toml
COPY --chown=1000:1000 config.toml /home/codex/.codex/config.toml

# Throwaway local viewer password, visible in the source and image metadata.
# Use 6-8 printable ASCII characters; override VNC_PASSWORD at runtime to change it.
ENV VNC_PASSWORD=codexdev \
    CODEX_HOME=/home/codex/.codex \
    DISPLAY=:1 \
    XDG_RUNTIME_DIR=/tmp/runtime-codex \
    SHELL=/usr/bin/pwsh \
    BROWSER=/usr/local/bin/container-browser.sh

USER codex
WORKDIR /workspace

ENTRYPOINT ["pwsh", "-NoLogo", "-NoProfile", "-NonInteractive", "-File", "/usr/local/bin/Start-Desktop.ps1"]
