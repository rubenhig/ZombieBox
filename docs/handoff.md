# Por dónde vamos (1 de enero de 2027)

Resumen para seguir en otro ordenador. El detalle está en las [issues](https://github.com/rubenhig/ZombieBox/issues), las [del backend](https://github.com/rubenhig/ZombieBox-backend/issues) y [roadmap.md](./roadmap.md). Al retomarlo, este archivo se puede borrar.

## Qué funciona

- **Versión 0.3.2 publicada** en https://zombiebox.rubenhig.com para Windows y macOS, y en el servidor del VPS.
- Cuentas con correo o Google, amigos, salas con código, modos por equipos e individuales, bots y Zombies. Las partidas online las decide el servidor; «Zombies en solitario» corre en el ordenador de quien juega y no suma a la cuenta.
- **Entrada con Google probada con una cuenta real.** La app de Google está en modo «Prueba»: solo entran las cuentas de su lista.
- **Publicación automática**: al subir `config/version` en una PR a `develop` se publican descargas y web, y el VPS se actualiza solo cuando nadie juega. Comprobado de principio a fin con la 0.3.2.
- **Manual todavía**: llevar al VPS los cambios de Nakama (`build/index.js`).

## Lo último

- [#134](https://github.com/rubenhig/ZombieBox/issues/134), en la 0.3.2: las balas ajenas te atravesaban sin darte. Contra bots, con 36 ms, pasan de 28 a entre 1 y 5 por cada 100 impactos. Entre jugadores queda más, sobre todo de cerca y con más latencia ([medidas](./decisions.md)). **Medido con bots; falta que lo confirme alguien jugando.**
- Los escupitajos de los demonios no se veían online. Arreglado en la misma versión.

## Qué toca ahora

1. **Antes del 5 de enero de 2027: el VPS caduca.** Hay que decidir si se renueva o se contrata otro. Para mudarlo: copiar la base de datos y el `.env` del servidor, instalar el backend en el nuevo, cambiar el DNS de `zombiebox-api` y `PUBLIC_ADDRESS`. Sin esto dejan de funcionar las cuentas y las partidas online.
2. Probar la 0.3.2 jugando: balas recibidas, moviéndose de lado, de cerca y de lejos.
3. Decidir si la app de Google pasa a «En producción», para que entre cualquier cuenta.
4. Primera partida con amigos por internet (#51, #90, #34).
5. Poner al día las issues del backend: #2, #4, #6, #7 y #8 están hechas en todo o en parte.
6. Después: arte, sonido y más mapas (#46), equilibrio, recuperar contraseña, emparejamiento (backend #5), mando (#52) y el cierre anómalo visto una vez en CI (#108).

## Ramas

No queda ninguna PR abierta. Todo el trabajo está en `develop` (juego) y `main` (backend), salvo este archivo, en `docs/handoff`, y `ci/macos-diagnosis`: un diagnóstico antiguo de por qué macOS cerraba la versión exportada, que no hace falta fusionar.

## Preparar el otro ordenador

1. Clonar los dos repositorios en la misma carpeta. Instalar Godot 4.5.1 (.NET), .NET SDK 8, Docker, Node y `gh`.
2. Juego: `tools/test.sh` y `tools/integration.sh`. Backend: `scripts/setup.sh` crea un `.env` local nuevo; después, `docker compose up -d` y `scripts/test.sh`.

**No está en git** y hay que llevarlo aparte si se quiere conservar: los archivos sin seguimiento, los `.env`, las claves SSH, la sesión de `gh`, la memoria de Claude Code y la base de datos local de pruebas.
