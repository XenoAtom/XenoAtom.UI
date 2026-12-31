# The computer of the comparison: Ubuntu with an X server without a screen, what NativeAOT needs to link, and what the apps need to run.
FROM ubuntu:26.04
ENV DEBIAN_FRONTEND=noninteractive DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 MSBUILDDISABLENODEREUSE=1
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates curl git clang lld zlib1g-dev libicu-dev \
  xvfb x11-utils openbox wmctrl imagemagick libxtst6 libxdamage1 libxfixes3 \
  libx11-6 libx11-xcb1 libxext6 libxi6 libxrandr2 libxcursor1 libxss1 libxkbcommon0 libxkbcommon-x11-0 libice6 libsm6 \
  libfontconfig1 fonts-dejavu-core dbus libgl1 libegl1 libgl1-mesa-dri mesa-vulkan-drivers libvulkan1
RUN curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 11.0.100 --install-dir /usr/share/dotnet && ln -s /usr/share/dotnet/dotnet /usr/bin/dotnet
