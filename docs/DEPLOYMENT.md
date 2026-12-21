# Deployment und Linux-Installation

## Ziel

Native Installation auf Debian Stable oder Ubuntu Server LTS, ohne Docker, Podman,
Kubernetes oder Container-Orchestrierung. Befehle sind für eine interaktive, root-geführte
Provisionierung plus non-interaktive Skript-Ausführung gedacht. Das endgültige Skript wird
erst Phase 12 erstellt; unten ist der verbindliche Installationsentwurf.

## Verzeichnis- und Benutzerkonzept

```text
/opt/meldeplattform/releases/<version>  # unveränderter Release
/opt/meldeplattform/current             # kontrollierter Symlink
/etc/meldeplattform/environment         # Secrets, root:meldeplattform 0640
/var/lib/meldeplattform/uploads         # Dateien, Dienstbenutzer 0700
/var/lib/meldeplattform/keys            # Data Protection, 0700
/var/backups/meldeplattform             # verschlüsselte, eingeschränkte Backups
/var/log?                               # bevorzugt journald, kein Anwendungslog im Web
```

`meldeplattform` ist Systembenutzer ohne Login-Shell. `postgres`, `www-data` und App-
Benutzer bleiben getrennt. Schreibrechte erhält die App nur in `/var/lib/meldeplattform`.
Nginx darf Uploads nicht direkt lesen.

## A. Betriebssystem vorbereiten

Als vertrauenswürdiger Admin:

```bash
sudo apt-get update
sudo apt-get --assume-yes dist-upgrade
sudo apt-get --assume-yes install ca-certificates curl gnupg ufw acl
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow OpenSSH
sudo ufw allow 'Nginx Full'
sudo ufw enable
```

SSH mit administrativ verwaltetem Key, `PermitRootLogin no`, keiner Passwortanmeldung,
`MaxAuthTries`/Timeouts und vorab getesteter Console/Rollback-Zugang; Änderungen nie
ungeprüft neu starten. Paketquellen müssen verifiziert sein.

## B. PostgreSQL

```bash
sudo apt-get --assume-yes install postgresql postgresql-client
sudo -u postgres createuser --no-superuser --no-createdb --no-createrole meldeplattform
sudo -u postgres createdb --owner=meldeplattform meldeplattform
sudo -u postgres psql -c "ALTER ROLE meldeplattform PASSWORD '<aus Secret-Quelle>';"
```

Der finale Ablauf erzeugt rollenbasiert starke Geheimnisse, trennt Migrations-/Laufzeitrolle,
verhindert Netzwerkzugriff über `listen_addresses`/`pg_hba.conf` außer lokal begründet und
prüft Verbindung. `peer` oder SCRAM wird bewusst je Automatisierung gewählt. Niemals
Passwort in Shell-History, Skriptversion oder Logs.

## C. .NET 10

Offizielles Microsoft-APT-Repository wird für die gewählte OS-Version gemäß aktueller
Microsoft-Anleitung mit verifizierter Signatur eingerichtet. Danach:

```bash
sudo apt-get update
sudo apt-get --assume-yes install aspnetcore-runtime-10.0
dotnet --list-runtimes
```

Die exakte Paketquelle und -Version wird zur Phase 12 gegen Microsoft dokumentiert; keine
veraltete Copy/Paste-Anleitung als dauerhaft wahr annehmen. Für Migrationen kann
runtime-eingeschränktes Tool bereitgestellt werden, sofern kein SDK nötig ist.

## D. Release, Konfiguration, Migration

CI/Build-Host erzeugt reproduzierbar `dotnet publish -c Release --self-contained false`.
Artefakte werden per Versionsname übertragen und hash-/Signaturgeprüft. Install-Skript:

```bash
sudo useradd --system --no-create-home --home-dir /nonexistent \
  --shell /usr/sbin/nologin meldeplattform
sudo install -d -o meldeplattform -g meldeplattform -m 0700 \
  /var/lib/meldeplattform/{uploads,keys,tmp}
sudo install -d -o root -g meldeplattform -m 0750 \
  /etc/meldeplattform /opt/meldeplattform
```

Migrationsbefehl ist explizit, versioniert und nutzt getrennte Credential-Datei. Vorher
Backup; danach Kompatibilität und Health Check. Vor Inbetriebnahme bleiben App-Benutzer und
Service nicht erreichbar. Konfiguration kommt aus `appsettings`-Defaults plus
systemd-Environment, nie aus eingecheckten produktiven Secrets.

## E. systemd

Der finale Unit-Entwurf verwendet `User=meldeplattform`, `Restart=on-failure`,
`WorkingDirectory=/opt/meldeplattform/current`, `ExecStart=/usr/bin/dotnet ...`,
`EnvironmentFile=...`, begrenzte Tasks/Memory, `NoNewPrivileges`, `PrivateTmp`,
`ProtectSystem=strict`, `ProtectHome=true`, `ReadWritePaths`, `UMask=0077`,
`RestrictAddressFamilies=AF_UNIX AF_INET AF_INET6`, Capability-Bounding leer,
`StandardOutput=journal`, `StandardError=journal`. Erst nach Validation:

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now meldeplattform
sudo systemctl status --no-pager meldeplattform
journalctl -u meldeplattform -n 100
```

Kestrel bindet nur `127.0.0.1` mit Unix Socket als zu prüfender Alternative.

## F. Nginx und TLS

Nginx nimmt 80/443 an, 80 nur HTTP→HTTPS, TLS 1.2/1.3, automatische Erneuerung nach
Betriebsmittel. Zertifikat über ACME (`certbot`/offizielle ACME-Integration) oder vom
Unternehmens-PKI-Prozess. Konfiguration enthält Request-Limit passend Uploadgrenze,
angemessene Timeouts, Forwarded Headers nur von Loopback und WebSocket/Long-Polling für
Blazor-Circuits. Sicherheitsheader stehen idealerweise an Nginx und Anwendung konsistent.

```bash
sudo apt-get --assume-yes install nginx
sudo nginx -t
sudo systemctl reload nginx
```

## G/H. Updates, Rollback und Wartung

`update.sh` ist idempotent und druckt/explizit bestätigt Zielversion. Ablauf: Wartungsfenster,
Backup, Artefaktprüfung, Migrationstest, Release entpacken, Service stoppen, Migration,
Symlink atomar wechseln, starten, internes und externes Health Check, Smoke-Test. Fehler
aktivieren kontrollierten App-Rollback; DB-Rollback erfolgt nur laut Migration-Plan, weil er
Datenverlust bedeuten kann. Das Skript stoppt ohne Änderung bei falschem Hash, Speicher- oder
Berechtigungsfehler.

Updates von OS, Runtime, PostgreSQL und Nginx erfolgen geprüft und zeitnah. Skripte
`install.sh`, `update.sh`, `backup.sh`, `restore.sh`, Unit-Datei und `nginx.conf` werden
erst in den vorgesehenen Phasen erzeugt und per Shellcheck/Integrationstest validiert.

