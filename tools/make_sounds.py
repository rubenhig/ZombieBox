#!/usr/bin/env python3
"""Genera los sonidos provisionales del juego en assets/sounds. Necesita numpy.

Son propios, sin licencias de terceros. Para cambiar uno, se edita aquí y se vuelve a ejecutar.
"""
import os
import wave
import zlib

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "assets", "sounds")
rng = None  # cada sonido tiene la suya, para que tocar uno no cambie los demás


def t(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def noise(seconds, low=0, high=20000):
    """Ruido entre dos frecuencias."""
    n = int(RATE * seconds)
    spectrum = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / RATE)
    spectrum *= 1 / (1 + (f / high) ** 4) * (1 - 1 / (1 + (f / max(low, 1)) ** 4) if low else 1)
    x = np.fft.irfft(spectrum, n)
    return x / np.abs(x).max()


def decay(seconds, speed):
    return np.exp(-t(seconds) * speed)


def tone(seconds, start, end=None):
    """Tono que se desliza de una frecuencia a otra."""
    end = end or start
    x = t(seconds)
    return np.sin(2 * np.pi * np.cumsum(start * (end / start) ** (x / seconds)) / RATE)


def mix(seconds, *parts):
    """Suma (retardo, volumen, sonido)."""
    out = np.zeros(int(RATE * seconds))
    for at, volume, sound in parts:
        i = int(at * RATE)
        sound = sound[: len(out) - i]
        out[i:i + len(sound)] += volume * sound
    return out


def click(pitch=2500):
    return noise(0.03, 800, pitch) * decay(0.03, 160)


def shot(crack, body, tail, speed):
    return np.tanh(2.2 * mix(0.45,
        (0, 1.0, noise(0.08, 900, crack) * decay(0.08, 55)),
        (0, 0.9, tone(0.16, body, body * 0.35) * decay(0.16, 24)),
        (0, tail, noise(0.45, 90, 1500) * decay(0.45, speed))))


def notes(*frequencies, each=0.12, length=0.35):
    return mix(each * len(frequencies) + length, *[
        (i * each, 0.6, (tone(length, f) + 0.3 * tone(length, 2 * f)) * decay(length, 9)) for i, f in enumerate(frequencies)])


def bell(seconds, f, speed):
    """Una campana pequeña: redonda, con el golpe algo más brillante que la cola."""
    return (tone(seconds, f) + 0.4 * tone(seconds, 2 * f) * decay(seconds, 6) + 0.18 * tone(seconds, 3.01 * f) * decay(seconds, 18)) * decay(seconds, speed) * np.minimum(1, t(seconds) / 0.002)


def chime(*parts, seconds):
    """Campanas en (retardo, frecuencia)."""
    return mix(seconds, *[(at, 0.6, bell(seconds - at, f, 7)) for at, f in parts])


def horn(seconds, f):
    """Un metal: muchos armónicos que se van apagando de agudo a grave, y dos voces casi iguales."""
    x = t(seconds)
    voice = sum(np.sin(2 * np.pi * f * n * x * tuned) / n * np.exp(-x * (0.8 + 1.3 * n)) for n in range(1, 8) if f * n < 6000 for tuned in (0.9985, 1.0015))
    return voice * np.minimum(1, x / 0.012) * np.minimum(1, (seconds - x) / 0.06)


def fanfare(*parts, seconds):
    """Metales en (retardo, frecuencia, duración)."""
    return mix(seconds, *[(at, 0.5, horn(length, f)) for at, f, length in parts])


def music_box(steps, seconds):
    """Melodía de caja de música: cada nota, en semitonos sobre do5, o None si es silencio. Corre cada vez más, para avisar."""
    each = np.linspace(1.35, 0.65, len(steps))
    at = np.concatenate([[0], np.cumsum(each)[:-1]]) * (seconds - 0.35) / each.sum()
    voice = lambda f: (tone(0.5, f) + 0.45 * tone(0.5, 3 * f) * decay(0.5, 9) + 0.2 * tone(0.5, 5.4 * f) * decay(0.5, 25)) * decay(0.5, 7)
    bass = [(a, 0.35, voice(261.63 * 2 ** (b / 12))) for a, b in zip(at[::4], [0, 5, -4, 7, 1, 8, -1, 7])]
    return mix(seconds, *[(a, 0.6, voice(523.25 * 2 ** (n / 12))) for a, n in zip(at, steps) if n is not None], *bass)


SOUNDS = {
    "pistol": (0.95, lambda: shot(9000, 190, 0.55, 13)),
    "machine_gun": (0.8, lambda: shot(6500, 150, 0.4, 20)),
    "reload": (0.5, lambda: mix(0.5, (0, 0.8, click(3000)), (0.05, 0.5, click(1800)), (0.33, 1, click(4200)), (0.37, 0.7, click(2200)))),
    "step": (0.35, lambda: mix(0.1, (0, 1, noise(0.1, 60, 420) * decay(0.1, 55)), (0.012, 0.25, noise(0.05, 900, 2600) * decay(0.05, 110)))),
    "wall_hit": (0.5, lambda: mix(0.18, (0, 1, noise(0.12, 700, 5000) * decay(0.12, 60)), (0, 0.4, tone(0.15, 900, 350) * decay(0.15, 45)))),
    "body_hit": (0.7, lambda: mix(0.2, (0, 1, noise(0.15, 80, 900) * decay(0.15, 35)), (0, 0.8, tone(0.12, 160, 70) * decay(0.12, 30)))),
    # Que se ha dado. Tienen que asomar sobre el arma propia, así que van en agudo, donde ella suena menos, y cada
    # uno con su ritmo: la bala, un golpecito seco; la explosión, dos golpes de chapa después del estampido; cegar,
    # un cristal que baja y tiembla.
    "hit_marker": (0.85, lambda: mix(0.12, (0, 0.8, noise(0.035, 3000, 12000) * decay(0.035, 110)), (0, 1, tone(0.11, 2350, 1900) * decay(0.11, 36)), (0, 0.5, tone(0.11, 3520) * decay(0.11, 42)))),
    "hit_blast": (0.9, lambda: mix(0.5, *[(at, volume, sum(share * tone(0.3, f) * decay(0.3, speed) for share, f, speed in ((1, 1870, 17), (0.8, 2790, 20), (0.6, 4130, 26))) + 0.7 * noise(0.3, 1800, 7000) * decay(0.3, 70)) for at, volume in ((0.07, 1), (0.17, 0.75))])),
    "hit_blind": (0.8, lambda: mix(0.85, *[(i * 0.085, 1 - 0.15 * i, (tone(0.55, f) + 0.45 * tone(0.55, 2.76 * f) * decay(0.55, 8)) * (0.7 + 0.3 * np.sin(2 * np.pi * 13 * t(0.55))) * decay(0.55, 7)) for i, f in enumerate((2637, 1976, 1319))])),
    "hurt": (0.8, lambda: mix(0.3, (0, 1, tone(0.25, 130, 55) * decay(0.25, 14)), (0, 0.5, noise(0.2, 100, 700) * decay(0.2, 22)))),
    "death": (0.8, lambda: mix(0.8, (0, 0.9, tone(0.6, 220, 50) * decay(0.6, 6)), (0, 0.4, noise(0.5, 60, 600) * decay(0.5, 10)))),
    # La baja de otro jugador, en tres capas que suenan a la vez: el golpe (un chasquido seco y un remate grave), una
    # nota que el juego sube con cada baja seguida y, si cierra la ronda o la partida, un golpe más hondo.
    "kill": (0.66, lambda: mix(0.42, (0, 1, noise(0.05, 1200, 8000) * decay(0.05, 70)), (0, 0.9, tone(0.09, 760, 260) * decay(0.09, 36)), (0.03, 0.95, np.tanh(3 * tone(0.36, 190, 62) * decay(0.36, 9)) * decay(0.36, 7)), (0.03, 0.35, noise(0.2, 90, 600) * decay(0.2, 20)))),
    "kill_note": (0.5, lambda: mix(0.6, (0.015, 1, bell(0.58, 659.26, 8)))),
    "kill_close": (0.8, lambda: mix(1.1, (0.05, 1, np.tanh(2.6 * tone(1.0, 170, 46) * decay(1.0, 3.5)) * decay(1.0, 2.5)), (0.05, 0.55, noise(0.7, 120, 900) * decay(0.7, 7)), (0, 0.6, noise(0.06, 900, 6000) * decay(0.06, 60)))),
    # La de un zombi: un toque apagado, para oír decenas.
    "kill_light": (0.42, lambda: mix(0.14, (0, 1, tone(0.12, 330, 120) * decay(0.12, 34)), (0, 0.5, noise(0.06, 500, 3200) * decay(0.06, 70)))),
    "big_fall": (0.75, lambda: np.tanh(1.5 * mix(0.9, (0, 1.2, tone(0.75, 150, 46) * decay(0.75, 6)), (0, 1, noise(0.5, 90, 700) * decay(0.5, 10)), (0.16, 0.5, noise(0.3, 60, 700) * decay(0.3, 16))))),
    # Lo que cambia en la partida. Lo bueno sube y acaba arriba; lo malo baja o se repite.
    "flag_taken": (0.55, lambda: chime((0, 493.88), (0.09, 659.26), (0.18, 987.77), seconds=0.75)),
    "flag_scored": (0.7, lambda: fanfare((0, 329.63, 0.16), (0.14, 415.3, 0.16), (0.28, 493.88, 0.16), (0.42, 659.26, 0.9), (0.42, 493.88, 0.9), seconds=1.5)),
    "flag_lost": (0.65, lambda: fanfare((0, 392, 0.2), (0.2, 311.13, 0.2), (0.4, 233.08, 0.9), (0.4, 155.56, 0.9), seconds=1.45)),
    "flag_alarm": (0.55, lambda: fanfare((0, 466.16, 0.13), (0.17, 349.23, 0.13), (0.34, 466.16, 0.13), (0.51, 349.23, 0.3), seconds=0.95)),
    "zone_taken": (0.5, lambda: chime((0, 659.26), (0.08, 830.61), seconds=0.55)),
    "zone_lost": (0.45, lambda: chime((0, 466.16), (0.1, 369.99), seconds=0.55)),
    "tag": (0.5, lambda: mix(0.45, (0, 0.5, click(6500)), (0.02, 0.8, bell(0.4, 1318.5, 11)), (0.07, 0.6, bell(0.35, 1975.5, 13)))),
    "round_won": (0.7, lambda: fanfare((0, 493.88, 0.14), (0.12, 659.26, 0.14), (0.24, 830.61, 0.8), (0.24, 493.88, 0.8), seconds=1.25)),
    "round_lost": (0.55, lambda: fanfare((0, 392, 0.22), (0.2, 311.13, 0.8), seconds=1.15)),
    "win": (0.82, lambda: mix(3.0, (0, 1, fanfare((0, 329.63, 0.16), (0.15, 329.63, 0.1), (0.26, 415.3, 0.18), (0.42, 493.88, 0.3), (0.66, 659.26, 2.0), (0.66, 493.88, 2.0), (0.66, 415.3, 2.0), (0.66, 164.81, 2.0), seconds=3.0)), (0.66, 0.8, tone(0.9, 82.4, 41.2) * decay(0.9, 4)), *[(0.75 + i * 0.07, 0.22, bell(0.9, f, 5)) for i, f in enumerate((1318.5, 1661.2, 1975.5, 2637))])),
    "lose": (0.7, lambda: fanfare((0, 392, 0.3), (0.28, 369.99, 0.3), (0.56, 311.13, 0.35), (0.9, 246.94, 1.5), (0.9, 196, 1.5), (0.9, 123.47, 1.5), seconds=2.6)),
    "wave_done": (0.68, lambda: mix(1.9, (0, 0.9, tone(0.7, 98, 41) * decay(0.7, 5)), (0.05, 1, fanfare((0, 293.66, 0.18), (0.16, 369.99, 0.18), (0.32, 440, 1.2), (0.32, 587.33, 1.2), seconds=1.8)))),
    # El arma: el cerrojo que se queda atrás sin balas, y el que vuelve al acabar de recargar.
    "dry": (0.45, lambda: mix(0.13, (0, 1, noise(0.03, 1800, 7500) * decay(0.03, 150)), (0.004, 0.7, tone(0.08, 1250, 900) * decay(0.08, 55)))),
    "reload_done": (0.6, lambda: mix(0.26, (0, 0.6, click(4600)), (0.055, 1, noise(0.05, 900, 6500) * decay(0.05, 85)), (0.055, 0.7, tone(0.14, 520, 300) * decay(0.14, 32)), (0.06, 0.3, tone(0.12, 2100, 1900) * decay(0.12, 40)))),
    "respawn": (0.5, lambda: notes(330, 440, 550, each=0.07, length=0.25)),
    "match_start": (0.6, lambda: notes(440, 440, 660, each=0.16)),
    "match_end": (0.6, lambda: notes(660, 550, 440, 330, each=0.17, length=0.6)),
    "shotgun": (0.98, lambda: np.tanh(1.6 * mix(0.6, (0, 1, noise(0.12, 300, 7000) * decay(0.12, 32)), (0, 1, tone(0.22, 120, 38) * decay(0.22, 15)), (0, 0.8, noise(0.6, 60, 1100) * decay(0.6, 9))))),
    "rifle": (0.98, lambda: mix(0.8, (0, 1, shot(14000, 240, 0.7, 8)), (0.09, 0.35, noise(0.6, 200, 2200) * decay(0.6, 7)))),
    "explosion": (1, lambda: np.tanh(2 * mix(1.4, (0, 1, noise(0.3, 80, 5000) * decay(0.3, 12)), (0, 1.2, tone(0.7, 90, 24) * decay(0.7, 5)), (0.03, 0.9, noise(1.3, 30, 700) * decay(1.3, 4))))),
    "groan": (0.6, lambda: mix(0.9, (0, 1, np.tanh(3 * tone(0.85, 95, 62) * (1 + 0.6 * np.sin(2 * np.pi * 23 * t(0.85))) * np.sin(np.pi * t(0.85) / 0.85))), (0, 0.35, noise(0.85, 200, 900) * np.sin(np.pi * t(0.85) / 0.85)))),
    "spit": (0.6, lambda: mix(0.3, (0, 1, noise(0.2, 300, 2200) * decay(0.2, 22)), (0, 0.8, tone(0.22, 420, 130) * decay(0.22, 16)))),
    "buy": (0.55, lambda: mix(0.5, (0, 0.5, click(3600)), (0.06, 0.7, tone(0.3, 1320) * decay(0.3, 12)), (0.13, 0.7, tone(0.35, 1760) * decay(0.35, 11)))),
    "door": (0.8, lambda: mix(1.0, (0, 1, noise(0.15, 100, 1500) * decay(0.15, 25)), (0.08, 0.6, noise(0.8, 120, 900) * np.sin(np.pi * t(0.8) / 0.8) * (1 + 0.5 * np.sin(2 * np.pi * 17 * t(0.8)))), (0.85, 1, tone(0.14, 140, 60) * decay(0.14, 25)))),
    "box": (0.5, lambda: notes(880, 660, 990, 740, each=0.07, length=0.3)),
    "fallen": (0.65, lambda: notes(440, 311, each=0.18, length=0.5)),
    "revive": (0.55, lambda: notes(392, 523, 784, each=0.09, length=0.4)),
    "wave": (0.7, lambda: mix(1.7, (0, 1, np.tanh(2 * tone(1.6, 73, 65)) * np.sin(np.pi * t(1.6) / 1.6)), (0, 0.5, tone(1.6, 110, 98) * np.sin(np.pi * t(1.6) / 1.6)))),
    "event": (0.65, lambda: notes(523, 622, 740, 1047, each=0.1, length=0.45)),
    "achievement": (0.55, lambda: notes(784, 988, 1175, 1568, each=0.08, length=0.5)),
    "smoke_throw": (0.5, lambda: mix(0.35, (0, 0.7, click(3400)), (0.05, 1, noise(0.28, 350, 2400) * np.sin(np.pi * t(0.28) / 0.28) ** 2))),
    "smoke_pop": (0.75, lambda: mix(2.2, (0, 1, tone(0.16, 150, 55) * decay(0.16, 22)), (0, 0.6, noise(0.12, 200, 2600) * decay(0.12, 35)), (0.04, 0.75, noise(2.1, 900, 5200) * np.minimum(1, t(2.1) / 0.08) * decay(2.1, 2.1)))),
    # Un soplido corto y el golpe del cerrojo, sin estampido.
    "silenced": (0.4, lambda: mix(0.2, (0, 1, noise(0.1, 500, 3200) * decay(0.1, 48)), (0, 0.5, tone(0.06, 320, 170) * decay(0.06, 50)), (0.045, 0.35, click(5200)))),
    # Más grave y seca que la metralleta, con un golpe metálico.
    "heavy": (0.95, lambda: np.tanh(2.4 * mix(0.4, (0, 1, noise(0.1, 200, 4200) * decay(0.1, 38)), (0, 1.3, tone(0.2, 105, 42) * decay(0.2, 17)), (0, 0.5, noise(0.4, 60, 800) * decay(0.4, 14)), (0.03, 0.25, tone(0.08, 1150, 900) * decay(0.08, 45))))),
    # El lanzagranadas: un taponazo hueco y el tambor que gira.
    "grenade_launcher": (0.9, lambda: np.tanh(1.8 * mix(0.45, (0, 1.2, tone(0.18, 190, 62) * decay(0.18, 17)), (0, 0.7, noise(0.14, 120, 1500) * decay(0.14, 30)), (0.02, 0.4, tone(0.16, 470, 300) * decay(0.16, 26)), (0.24, 0.25, click(3200)), (0.3, 0.3, click(2200))))),
    # La cegadora: rebota con un tintineo, estalla seca y a quien ciega le deja un pitido que se apaga.
    "flash_land": (0.6, lambda: mix(0.5, (0, 0.8, click(4200)), (0, 0.6, tone(0.12, 2600, 2300) * decay(0.12, 30)), (0.13, 0.5, click(3900)), (0.13, 0.35, tone(0.1, 2900, 2600) * decay(0.1, 35)), (0.3, 0.45, tone(0.16, 1900) * decay(0.16, 18)))),
    "flash_pop": (0.85, lambda: mix(0.9, (0, 1, noise(0.18, 600, 9000) * decay(0.18, 28)), (0, 0.9, tone(0.2, 210, 60) * decay(0.2, 18)), (0.03, 0.3, noise(0.8, 300, 2500) * decay(0.8, 7)))),
    "flash_blind": (0.3, lambda: mix(1.5, (0, 1, tone(1.45, 3150) * np.minimum(1, t(1.45) / 0.03) * decay(1.45, 2.6)), (0, 0.5, tone(1.45, 2080) * np.minimum(1, t(1.45) / 0.03) * decay(1.45, 3.2)))),
    "camera_set": (0.45, lambda: mix(0.3, (0, 1, click(2600)), (0.07, 0.6, tone(0.16, 1560) * decay(0.16, 22)))),
    "camera_beep": (0.5, lambda: mix(0.28, (0, 1, tone(0.07, 2090) * decay(0.07, 18)), (0.11, 0.8, tone(0.07, 2090) * decay(0.07, 18)))),
    "camera_break": (0.6, lambda: mix(0.5, (0, 1, noise(0.12, 1800, 9000) * decay(0.12, 30)), (0.02, 0.7, tone(0.4, 1900, 260) * decay(0.4, 9)))),
    "camera_alert": (0.55, lambda: notes(988, 1319, each=0.09, length=0.28)),
    # El impulso: un soplo que sube y baja deprisa, con el arrastre de las botas al salir.
    "dash": (0.6, lambda: mix(0.34, (0, 1, noise(0.3, 500, 3800) * np.sin(np.pi * np.minimum(1, t(0.3) / 0.3) ** 0.6) ** 2), (0, 0.8, noise(0.1, 90, 700) * decay(0.1, 40)))),
    "mark": (0.45, lambda: notes(880, 1175, each=0.07, length=0.2)),
    "mark_alert": (0.6, lambda: notes(988, 988, 740, each=0.08, length=0.25)),
    "medal": (0.5, lambda: notes(1175, 1760, each=0.07, length=0.45)),
    # Una cantinela propia, algo torcida: suena a juguete y a que algo va mal.
    "doll": (0.7, lambda: music_box([0, 7, 3, None, 8, 7, 5, 2, 3, 10, 7, None, 11, 8, 7, 1, 0, 6, 3, 8, 12, 11, 8, 5, 7, 1, 2, 6, 11, 12], 5)),
}

os.makedirs(OUT, exist_ok=True)
for name, (peak, make) in SOUNDS.items():
    rng = np.random.default_rng(zlib.crc32(name.encode()))
    x = make()
    fade = np.minimum(1, np.arange(len(x))[::-1] / (0.01 * RATE))  # sin chasquido al acabar
    x = x * fade
    x = x / np.abs(x).max() * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{name:12} {len(x) / RATE:.2f} s, pico {np.abs(x).max():.2f}")
