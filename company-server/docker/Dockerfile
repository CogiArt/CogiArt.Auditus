# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
#
# Image of one Auditus instance for a company server (docs/company-server.md): the API with the UI in wwwroot, the WhatsApp helper
# (built here with the toolchain pinned in CogiArt.Auditus.Helpers/go.mod) and the Signal helper (prebuilt by sm-build, passed in as
# the named build context "sm" and checked against deploy/auditus-sm.pin). .NET is inside the image (owner decision 2026-12-07; MIT
# runtime from Microsoft's aspnet image). Runs as "app" (uid 1654); data in /var/lib/auditus; no secret is part of the image (they come
# as files at run time, AUDITUS_SECRETS_DIRECTORY). Build context: the repository root. The API embeds deploy/auditus-sm.pin and
# deploy/auditus-sm-signing.pub, so these two files are the only part of deploy/ in the build context.
# The CogiArt.Common library (git submodule common/CogiArt.Common, pinned by the gitlink) is compiled into UI and API from its sources, so
# the build context must hold the initialised submodule at the pinned commit (clone with --recurse-submodules, or run
# git submodule update --init before the build). Its README.md is copied first: a missing submodule stops the build at that line.
#
# Build: docker buildx build -f company-server/docker/Dockerfile --build-context sm=<folder with auditus-sm-linux-amd64 and
#        THIRD-PARTY-NOTICES.txt> --build-arg AUDITUS_SM_SHA256=<pin> --build-arg AUDITUS_COMMIT=<sha> --build-arg STT_VERSION=<pin> .

FROM node:24-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f AS ui
WORKDIR /src
COPY common/CogiArt.Common/README.md common/CogiArt.Common/README.md
COPY CogiArt.Auditus.Ui/package.json CogiArt.Auditus.Ui/package-lock.json CogiArt.Auditus.Ui/
RUN cd CogiArt.Auditus.Ui && npm ci --ignore-scripts --no-audit --no-fund --loglevel=error
COPY common/CogiArt.Common/CogiArt.Common.Ui/src/ common/CogiArt.Common/CogiArt.Common.Ui/src/
COPY CogiArt.Auditus.Ui/ CogiArt.Auditus.Ui/
RUN mkdir -p CogiArt.Auditus.Api/wwwroot && cd CogiArt.Auditus.Ui && NG_CLI_ANALYTICS=false npm run build --silent \
 && test -s /src/CogiArt.Auditus.Api/wwwroot/index.html

FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS api
WORKDIR /src
COPY common/CogiArt.Common/README.md common/CogiArt.Common/README.md
COPY common/CogiArt.Common/CogiArt.Common.Api/ common/CogiArt.Common/CogiArt.Common.Api/
COPY CogiArt.Auditus.Api/ CogiArt.Auditus.Api/
COPY deploy/auditus-sm.pin deploy/auditus-sm-signing.pub deploy/
COPY --from=ui /src/CogiArt.Auditus.Api/wwwroot/ CogiArt.Auditus.Api/wwwroot/
RUN DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet publish CogiArt.Auditus.Api/CogiArt.Auditus.Api.csproj -c Release -r linux-x64 \
      --self-contained false -p:UseAppHost=false -o /out -v quiet -nologo \
 && test -s /out/CogiArt.Common.Api.dll \
 && rm -f /out/appsettings.Development.json

FROM golang:1.27.4-bookworm@sha256:ce59b41415e2524ae99926fe1f37ce48ba8c194dcbd2a56a65436cdcefa2bd34 AS wa
WORKDIR /src
COPY CogiArt.Auditus.Helpers/ CogiArt.Auditus.Helpers/
RUN cd CogiArt.Auditus.Helpers && GOTOOLCHAIN=local CGO_ENABLED=0 GOFLAGS= GOOS=linux GOARCH=amd64 GOAMD64=v1 \
      go build -trimpath -buildvcs=false -ldflags='-s -w -buildid=' -o /out/auditus-wa ./cmd/auditus-wa

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS final
ARG AUDITUS_SM_SHA256
ARG AUDITUS_COMMIT
ARG STT_VERSION
WORKDIR /app
COPY --from=api /out/ /app/
COPY --from=wa /out/auditus-wa /app/helpers/auditus-wa
COPY --from=sm auditus-sm-linux-amd64 /app/helpers/auditus-sm
COPY --from=sm THIRD-PARTY-NOTICES.txt /app/helpers/THIRD-PARTY-NOTICES-auditus-sm.txt
COPY LICENSE /app/LICENSE
RUN echo "${AUDITUS_SM_SHA256}  /app/helpers/auditus-sm" | sha256sum --check --quiet - \
 && chmod 0755 /app/helpers/auditus-wa /app/helpers/auditus-sm \
 && wa="$(sha256sum /app/helpers/auditus-wa | cut -d' ' -f1)" \
 && printf '{"Helpers":{"WhatsApp":{"Path":"/app/helpers/auditus-wa","Sha256":"%s"},"Signal":{"Path":"/app/helpers/auditus-sm","Sha256":"%s"}}}\n' \
      "$wa" "${AUDITUS_SM_SHA256}" > /app/appsettings.Production.json \
 && mkdir -p /var/lib/auditus && chown app:app /var/lib/auditus && chmod 0700 /var/lib/auditus
ENV ASPNETCORE_ENVIRONMENT=Production DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 HOME=/var/lib/auditus
LABEL org.opencontainers.image.source="https://github.com/CogiArt/CogiArt.Auditus" \
      org.opencontainers.image.revision="${AUDITUS_COMMIT}" \
      org.opencontainers.image.licenses="AGPL-3.0-only" \
      org.klacks.stt-version="${STT_VERSION}"
USER app
VOLUME /var/lib/auditus
ENTRYPOINT ["dotnet", "/app/CogiArt.Auditus.Api.dll"]
