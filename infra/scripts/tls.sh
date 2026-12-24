#!/usr/bin/env bash
# First certificate:  bash infra/scripts/tls.sh init     (before the first deploy, port 80 must be free)
# Renewal by cron:    bash infra/scripts/tls.sh renew
set -euo pipefail
# shellcheck source=infra/scripts/common.sh
source infra/scripts/common.sh

export IMAGE_TAG
IMAGE_TAG=$(cat .current-tag 2>/dev/null || echo none)
domain=$(env_value DOMAIN_NAME)
email=$(env_value ACME_EMAIL)
[[ -n $domain && -n $email ]] || { echo "Set DOMAIN_NAME and ACME_EMAIL in .env"; exit 1; }

case ${1:-} in
  init)
    # Nginx cannot start without a certificate, so certbot answers on port 80 by itself.
    compose run --rm -p 80:80 certbot certonly --standalone \
      -d "$domain" -m "$email" --agree-tos --no-eff-email --non-interactive
    ;;
  renew)
    compose run --rm certbot renew --webroot -w /var/www/certbot --quiet
    compose exec -T edge nginx -s reload
    ;;
  *) echo "Use: tls.sh init | renew"; exit 1 ;;
esac
