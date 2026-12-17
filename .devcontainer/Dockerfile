FROM mcr.microsoft.com/devcontainers/base:bookworm

ARG JUST_VERSION=1.59.0
ARG JUST_LSP_VERSION=0.13.1
ARG SQLCMD_VERSION=1.11.0
ARG ACTIONLINT_VERSION=1.7.12
ARG SHELLCHECK_VERSION=0.11.0
# Terraform releases from before 5 December 2026 only; keep in sync with CI.
ARG TERRAFORM_VERSION=1.15.8

ENV DOTNET_GENERATE_ASPNET_CERTIFICATE=false

RUN arch="$(uname -m)" \
 && curl -fsSL "https://github.com/casey/just/releases/download/${JUST_VERSION}/just-${JUST_VERSION}-${arch}-unknown-linux-musl.tar.gz" \
    | tar -xz -C /usr/local/bin just \
 && just --version

RUN arch="$(uname -m)" \
 && curl -fsSL "https://github.com/terror/just-lsp/releases/download/${JUST_LSP_VERSION}/just-lsp-${JUST_LSP_VERSION}-${arch}-unknown-linux-musl.tar.gz" \
    | tar -xz -C /usr/local/bin ./just-lsp \
 && just-lsp --version

RUN arch="$(dpkg --print-architecture)" \
 && curl -fsSL "https://github.com/microsoft/go-sqlcmd/releases/download/v${SQLCMD_VERSION}/sqlcmd-linux-${arch}.tar.bz2" \
    | tar -xj -C /usr/local/bin sqlcmd \
 && sqlcmd --version

RUN arch="$(dpkg --print-architecture)" \
 && curl -fsSL "https://github.com/rhysd/actionlint/releases/download/v${ACTIONLINT_VERSION}/actionlint_${ACTIONLINT_VERSION}_linux_${arch}.tar.gz" \
    -o /tmp/actionlint.tar.gz \
 && tar -xzf /tmp/actionlint.tar.gz -C /usr/local/bin actionlint \
 && rm /tmp/actionlint.tar.gz \
 && actionlint -version

RUN arch="$(dpkg --print-architecture)" \
 && curl -fsSL "https://releases.hashicorp.com/terraform/${TERRAFORM_VERSION}/terraform_${TERRAFORM_VERSION}_linux_${arch}.zip" \
    -o /tmp/terraform.zip \
 && unzip -o /tmp/terraform.zip terraform -d /usr/local/bin \
 && rm /tmp/terraform.zip \
 && terraform version

RUN arch="$(uname -m)" \
 && curl -fsSL "https://github.com/koalaman/shellcheck/releases/download/v${SHELLCHECK_VERSION}/shellcheck-v${SHELLCHECK_VERSION}.linux.${arch}.tar.xz" \
    | tar -xJ --strip-components=1 -C /usr/local/bin "shellcheck-v${SHELLCHECK_VERSION}/shellcheck" \
 && shellcheck --version

RUN apt-get update \
 && apt-get install -y --no-install-recommends libnss3-tools \
 && rm -rf /var/lib/apt/lists/*
