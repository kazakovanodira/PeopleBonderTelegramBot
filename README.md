# PeopleBonder — Telegram Bonding Bot

A production-ready Telegram bot that sends an AI-generated bonding task to your group every day.

## Architecture

- **ASP.NET Core** web app (handles the webhook HTTP endpoint)
- **Telegram.Bot** library for all Telegram communication
- **Anthropic Claude** for AI-generated daily tasks (falls back to a built-in list if no API key)
- **Serilog** for structured logging with daily rolling files
- **systemd** for process management on the VPS
- **nginx** as a reverse proxy for TLS termination

## Commands

| Command | Who can use it | Where |
|---|---|---|
| `/next` | Group admins | Group only |
| `/stop` | Group admins or bot owner | Group or DM |
| `/start` | Group admins or bot owner | Group or DM |
| `/status` | Anyone | Anywhere |

## Local Development

### 1. Prerequisites

```bash
dotnet --version   # needs 8.0+
```

### 2. Create your Telegram bot

1. Message [@BotFather](https://t.me/BotFather) on Telegram
2. Send `/newbot` and follow the prompts
3. Copy the token (looks like `123456789:ABCdef...`)
4. Add the bot to your group and make it an admin
5. Get your group chat ID: add [@userinfobot](https://t.me/userinfobot) to the group briefly
6. Get your personal Telegram user ID from @userinfobot

### 3. Store secrets locally

```bash
cd PeopleBonder
dotnet user-secrets init
dotnet user-secrets set "Bot:Token" "YOUR_BOT_TOKEN"
dotnet user-secrets set "Bot:GroupChatId" "-100YOUR_GROUP_ID"
dotnet user-secrets set "Bot:AdminUserId" "YOUR_USER_ID"
dotnet user-secrets set "Bot:WebhookSecretToken" "any-random-string-32-chars"
dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-YOUR_KEY"  # optional
```

### 4. Set up a local webhook tunnel

Telegram needs to reach your machine for webhooks. Use ngrok:

```bash
# Install ngrok from https://ngrok.com then:
ngrok http 5000
# Copy the https URL, e.g. https://abc123.ngrok-free.app
```

Then set it in user-secrets:

```bash
dotnet user-secrets set "Bot:WebhookUrl" "https://abc123.ngrok-free.app"
```

### 5. Run

```bash
dotnet run
# Watch the logs — you should see "Webhook set" on startup
```

Send `/status` to your Telegram group to verify the bot responds.

---

## Production Deployment (VPS)

### 1. Provision a VPS

Any Ubuntu 22.04 VPS works. Recommended:
- [Hetzner](https://hetzner.com) CX22 — €4/month, Frankfurt or Helsinki
- [DigitalOcean](https://digitalocean.com) Basic Droplet — $6/month
- [Vultr](https://vultr.com) — $6/month

### 2. Point a domain at your VPS

Buy a cheap domain or use a subdomain. Add an A record pointing to your VPS IP.
Telegram requires a real domain with valid TLS for webhooks — an IP address alone won't work.

### 3. Install dependencies on the VPS

```bash
# .NET 8
wget https://packages.microsoft.com/config/ubuntu/22.04/packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
sudo apt update && sudo apt install -y dotnet-runtime-8.0

# nginx + certbot
sudo apt install -y nginx certbot python3-certbot-nginx
```

### 4. Create a dedicated user

```bash
sudo useradd -m -s /bin/bash botuser
sudo mkdir -p /opt/peoplebonder/logs
sudo chown -R botuser:botuser /opt/peoplebonder
```

### 5. Publish and deploy the app

On your local machine:

```bash
dotnet publish -c Release -r linux-x64 --self-contained false -o ./publish
scp -r ./publish/* user@YOUR_VPS_IP:/opt/peoplebonder/
```

### 6. Configure nginx

```bash
sudo cp nginx.conf /etc/nginx/sites-available/peoplebonder
# Edit it — replace yourdomain.com with your actual domain
sudo nano /etc/nginx/sites-available/peoplebonder

sudo ln -s /etc/nginx/sites-available/peoplebonder /etc/nginx/sites-enabled/
sudo certbot --nginx -d yourdomain.com   # gets a free TLS cert from Let's Encrypt
sudo nginx -t && sudo systemctl reload nginx
```

### 7. Configure and start the systemd service

```bash
# Edit the service file — fill in your real secrets
sudo nano /path/to/peoplebonder.service

sudo cp peoplebonder.service /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable peoplebonder
sudo systemctl start peoplebonder

# Watch the logs
sudo journalctl -u peoplebonder -f
```

### 8. Verify

```bash
# Check the webhook health
curl https://yourdomain.com/health

# Check bot info via Telegram API
curl https://api.telegram.org/botYOUR_TOKEN/getWebhookInfo
```

---

## Running Tests

```bash
cd Tests
dotnet test --logger "console;verbosity=normal"
```

---

## Generating a webhook secret token

The webhook secret token prevents strangers from sending fake updates to your bot.
Generate a secure one:

```bash
openssl rand -hex 32
```

---

## Environment variable reference

All config can be set via environment variables using `__` as the section separator:

| Variable | Description |
|---|---|
| `BOT__TOKEN` | Your Telegram bot token from BotFather |
| `BOT__WEBHOOKURL` | Public HTTPS base URL (no trailing slash) |
| `BOT__WEBHOOKSECRETTOKEN` | Random secret — must match what you give Telegram |
| `BOT__GROUPCHATID` | Telegram group chat ID (negative number) |
| `BOT__ADMINUSERID` | Your personal Telegram user ID |
| `BOT__DAILYTASKHOURUTC` | Hour (UTC) to send daily task (0–23, default 9) |
| `BOT__DAILYTASKMINUTEUTC` | Minute to send daily task (0–59, default 0) |
| `ANTHROPIC__APIKEY` | Anthropic API key (optional — uses fallback list if missing) |
| `ANTHROPIC__MODEL` | Claude model to use (default: claude-sonnet-4-20250514) |

---

## How webhooks work (plain English)

When your bot is deployed, Telegram needs to know where to send messages. On startup,
the bot calls `SetWebhook` and gives Telegram your HTTPS URL. From that point on,
every time someone sends a message in your group, Telegram makes an HTTP POST to your
`/webhook` endpoint — immediately, within milliseconds.

Your bot validates the request (via the secret token header), processes the message,
and returns HTTP 200. If you return anything else, or take more than ~30 seconds,
Telegram will retry. That's the entire webhook flow.

The alternative (long polling) is where your bot asks Telegram "any new messages?" in
a loop. Both work; webhooks are more efficient at scale and have lower latency.
