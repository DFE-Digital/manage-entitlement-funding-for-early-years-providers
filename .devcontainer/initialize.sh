#!/usr/bin/env sh
set -eu

cd "$(dirname "$0")"
umask 077

if [ ! -f .env ]; then
    password="$(openssl rand -hex 32)"
    printf 'MSSQL_SA_PASSWORD=Aa1!%s\n' "$password" > .env
fi

# Let the non-root mock process read its host-owned private keystore.
if ! grep -q '^MOCK_OIDC_UID=' .env; then
    printf 'MOCK_OIDC_UID=%s\n' "$(id -u)" >> .env
fi

if [ ! -f certs/mock-oidc.p12 ] || [ ! -f certs/mock-oidc.crt ]; then
    mkdir -p certs
    trap 'rm -f certs/mock-oidc.key certs/mock-oidc.p12.tmp' 0
    openssl req -x509 -newkey rsa:2048 -nodes -sha256 -days 365 \
        -subj "/CN=mock-oidc" \
        -addext "subjectAltName=DNS:localhost,IP:127.0.0.1,IP:::1" \
        -addext "basicConstraints=critical,CA:FALSE" \
        -addext "extendedKeyUsage=serverAuth" \
        -keyout certs/mock-oidc.key -out certs/mock-oidc.crt
    openssl pkcs12 -export -name mock-oidc \
        -inkey certs/mock-oidc.key -in certs/mock-oidc.crt \
        -out certs/mock-oidc.p12.tmp -passout pass:
    mv certs/mock-oidc.p12.tmp certs/mock-oidc.p12
fi

openssl rehash certs
