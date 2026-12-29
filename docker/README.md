# Servidor dedicado en Docker

Imagen con Godot 4.5.1 y el juego compilado, para Intel y Apple Silicon. Escucha en el puerto **7777/UDP**.

```bash
docker compose -f docker/docker-compose.yml up -d --build   # arrancar con el código actual
docker compose -f docker/docker-compose.yml logs -f         # ver registros
docker compose -f docker/docker-compose.yml down            # parar
```

El código va dentro de la imagen: si lo cambias, repite el primer comando.

En VSCode, "Multiplayer Simulation (Docker Server + 2 Clients)" lo arranca junto a dos clientes.

## Que entren amigos por internet

El servidor y el juego deben ser de la **misma versión** (se ve en la esquina del menú). Hace falta que el puerto **7777/UDP** sea accesible desde fuera.

**En tu ordenador, gratis.** Arráncalo con el primer comando y elige una:
- **Red privada**, como Tailscale: cada uno la instala, os unís a la misma red y tus amigos entran con la dirección que te da. No hay que tocar el router.
- **Abrir el puerto en el router**: redirige 7777/UDP a tu ordenador y da tu IP pública. Con algunas operadoras no funciona, porque comparten la IP entre clientes (CG-NAT).

**En un servidor alquilado, siempre encendido.** Con Docker instalado:

```bash
git clone https://github.com/rubenhig/ZombieBox.git && cd ZombieBox
docker compose -f docker/docker-compose.yml up -d --build
sudo ufw allow 7777/udp   # si usa ufw; revisa también el cortafuegos del proveedor
```

Con `-f docker/docker-compose.playtest.yml` además del otro archivo, se activa el panel de ajuste (F2) y se guarda un resumen de cada partida.

Para actualizar: `git pull` y repetir el segundo comando.
