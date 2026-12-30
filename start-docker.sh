#!/bin/bash
# Bouwt en start Seinhuis in Docker, wacht tot het werkt en opent de browser.
cd "$(dirname "$0")" || exit 1
poort="${SEINHUIS_POORT:-8080}"
command -v docker >/dev/null || { echo "Docker is niet geïnstalleerd. Zie README.md, 'Met Docker op Linux'."; exit 1; }
docker compose version >/dev/null 2>&1 || { echo "Het onderdeel 'docker compose' ontbreekt. Zie README.md."; exit 1; }
docker info >/dev/null 2>&1 || { echo "Docker draait niet, of je mag het niet gebruiken. Probeer: sudo ./start-docker.sh"; exit 1; }
docker compose up -d --build || { echo "Starten lukte niet. Is poort $poort al bezet? Probeer: SEINHUIS_POORT=8090 ./start-docker.sh"; exit 1; }
for _ in $(seq 60); do
  if [ "$(docker inspect -f '{{.State.Health.Status}}' seinhuis 2>/dev/null)" = healthy ]; then
    echo "Seinhuis draait op http://localhost:$poort"
    ip=$(hostname -I 2>/dev/null | awk '{print $1}')
    [ -n "$ip" ] && echo "Op je telefoon: http://$ip:$poort"
    [ -n "$DISPLAY$WAYLAND_DISPLAY" ] && [ "$(id -u)" != 0 ] && xdg-open "http://localhost:$poort" >/dev/null 2>&1
    exit 0
  fi
  sleep 2
done
echo "Seinhuis start niet goed. Kijk met: docker compose logs"; exit 1
