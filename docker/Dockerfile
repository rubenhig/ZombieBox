# Servidor dedicado de ZombieBox. Se construye desde la raíz del repo:
#   docker build -f docker/Dockerfile -t zombiebox-server .
FROM mcr.microsoft.com/dotnet/sdk:8.0

ARG GODOT_VERSION=4.5.1
ARG TARGETARCH=amd64
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1

RUN apt-get update \
    && apt-get install -y --no-install-recommends unzip wget libfontconfig1 \
    && rm -rf /var/lib/apt/lists/*

RUN case "$TARGETARCH" in amd64) arch=x86_64 ;; arm64) arch=arm64 ;; *) echo "Arquitectura no soportada: $TARGETARCH"; exit 1 ;; esac \
    && name="Godot_v${GODOT_VERSION}-stable_mono_linux" \
    && wget -q -O /tmp/godot.zip "https://github.com/godotengine/godot-builds/releases/download/${GODOT_VERSION}-stable/${name}_${arch}.zip" \
    && unzip -q /tmp/godot.zip -d /opt && rm /tmp/godot.zip \
    && ln -s "/opt/${name}_${arch}/${name}.${arch}" /usr/local/bin/godot

WORKDIR /app
COPY . .
RUN dotnet build --nologo -v quiet && godot --headless --path . --import

EXPOSE 7777/udp
ENTRYPOINT ["godot", "--headless", "--path", "/app", "--"]
CMD ["--server", "--port", "7777"]
