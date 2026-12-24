#!/usr/bin/env bash
# Run once as root on a new Ubuntu 24.04 server:  bash server-setup.sh "ssh-ed25519 AAAA... you"
# Keep the current SSH window open until a login as "deploy" works in a second window.
set -euo pipefail
[[ $EUID -eq 0 ]] || { echo "Run as root"; exit 1; }
pubkey=${1:?Give the public SSH key for the deploy user}

apt-get update
apt-get install -y ca-certificates curl ufw fail2ban unattended-upgrades rclone openssl rsync
command -v docker >/dev/null || curl -fsSL https://get.docker.com | sh

id deploy &>/dev/null || adduser --disabled-password --gecos "" deploy
usermod -aG docker deploy
install -d -m 700 -o deploy -g deploy /home/deploy/.ssh
echo "$pubkey" > /home/deploy/.ssh/authorized_keys
chown deploy:deploy /home/deploy/.ssh/authorized_keys
chmod 600 /home/deploy/.ssh/authorized_keys

# The first matching file wins in sshd, so the name starts with 00.
cat > /etc/ssh/sshd_config.d/00-clinic.conf <<'EOF'
PasswordAuthentication no
PermitRootLogin prohibit-password
EOF
sshd -t
systemctl reload ssh

ufw default deny incoming
ufw default allow outgoing
ufw allow OpenSSH
ufw allow 80/tcp
ufw allow 443/tcp
ufw --force enable

install -d -o deploy -g deploy /opt/medicarelocal /var/backups/medicarelocal
cat > /etc/cron.d/medicarelocal <<'EOF'
17 3,15 * * * deploy cd /opt/medicarelocal && bash infra/scripts/tls.sh renew >> /var/backups/medicarelocal/tls.log 2>&1
40 20 * * *   deploy cd /opt/medicarelocal && bash infra/scripts/backup.sh >> /var/backups/medicarelocal/backup.log 2>&1
EOF
echo "Done. Test: ssh deploy@this-server. Cron uses the server time zone: $(timedatectl show -p Timezone --value)"
