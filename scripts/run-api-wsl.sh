#!/usr/bin/env bash
# Runs the API server in Ubuntu (WSL), connected to SQL Server on Windows.
#
# Why WSL: Windows Smart App Control blocks the locally built server on this
# machine, and the owner chose to keep it on.
#
# One-time setup (see README): SQL Server TCP on port 1433, SQL logins enabled,
# a firewall rule for the WSL network, and the kg_app password in
# ~/.config/kindergarten-manager/db-password (never inside the repository).
set -euo pipefail

password_file="$HOME/.config/kindergarten-manager/db-password"
if [[ ! -s "$password_file" ]]; then
    echo "Missing $password_file" >&2
    exit 1
fi

# In WSL, Windows is the default gateway. Its address can change after a restart.
windows_host=$(ip route show default | awk '{print $3}')

export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__KindergartenManager="Server=${windows_host},1433;Database=KindergartenManager;User Id=kg_app;Password=$(cat "$password_file");TrustServerCertificate=True"

cd "$(dirname "$0")/.."
exec dotnet run --project src/KindergartenManager.Api --launch-profile http
