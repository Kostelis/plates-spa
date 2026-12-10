#!/bin/sh
# Creates a self-signed certificate for localhost on the first start (nginx runs /docker-entrypoint.d/ scripts before it starts).
# The folder is a bind mount (./client/certs), so the certificate survives rebuilds and `docker compose down -v`;
# it outlives the 365 days too, so one within a day of expiry is replaced.
set -eu

dir=/etc/nginx/certs
action=created
if [ -f "$dir/localhost.crt" ] && [ -f "$dir/localhost.key" ]; then
    if openssl x509 -checkend 86400 -noout -in "$dir/localhost.crt" > /dev/null; then
        exit 0
    fi
    action=renewed
fi

mkdir -p "$dir"
openssl req -x509 -newkey rsa:2048 -nodes -days 365 \
    -subj "/CN=localhost" \
    -addext "subjectAltName=DNS:localhost,IP:127.0.0.1" \
    -keyout "$dir/localhost.key" -out "$dir/localhost.crt"
echo "$0: $action a self-signed certificate in $dir"
