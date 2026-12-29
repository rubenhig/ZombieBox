# Servidor dedicado en Docker

Imagen con Godot 4.5.1 y el juego compilado, para Intel y Apple Silicon. Escucha en el puerto **7777/UDP**.

```bash
docker compose -f docker/docker-compose.yml up -d --build   # arrancar con el código actual
docker compose -f docker/docker-compose.yml logs -f         # ver registros
docker compose -f docker/docker-compose.yml down            # parar
```

El código va dentro de la imagen: si lo cambias, repite el primer comando.

En VSCode, "Multiplayer Simulation (Docker Server + 2 Clients)" lo arranca junto a dos clientes.
