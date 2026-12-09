FROM mcr.microsoft.com/devcontainers/base:bookworm

ARG JUST_VERSION=1.59.0
ARG SQLCMD_VERSION=1.11.0

ENV DOTNET_GENERATE_ASPNET_CERTIFICATE=false

RUN arch="$(uname -m)" \
 && curl -fsSL "https://github.com/casey/just/releases/download/${JUST_VERSION}/just-${JUST_VERSION}-${arch}-unknown-linux-musl.tar.gz" \
    | tar -xz -C /usr/local/bin just \
 && just --version

RUN arch="$(dpkg --print-architecture)" \
 && curl -fsSL "https://github.com/microsoft/go-sqlcmd/releases/download/v${SQLCMD_VERSION}/sqlcmd-linux-${arch}.tar.bz2" \
    | tar -xj -C /usr/local/bin sqlcmd \
 && sqlcmd --version
