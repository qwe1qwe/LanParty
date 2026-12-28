# Dedicated Server für LAN PARTY samt Browserversion. Build-Kontext ist der Projektordner:
#   docker build -f Server/Dockerfile -t lanparty .
# In Server/web gehört der WebGL-Build (Inhalt von Build/Web). Ohne ihn entsteht nur der Spielserver.
# Das fertige Image mit Browserversion baut der GitHub-Workflow.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Assets/LanParty/Core Assets/LanParty/Core
COPY Assets/LanParty/Net Assets/LanParty/Net
COPY Assets/Plugins/LiteNetLib Assets/Plugins/LiteNetLib
COPY Server/Directory.Build.props Server/
COPY Server/LanParty.Shared Server/LanParty.Shared
COPY Server/LanParty.Server Server/LanParty.Server
RUN dotnet publish Server/LanParty.Server -c Release -o /app -p:UseAppHost=false -p:LanPartyFramework=net10.0

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
COPY Server/web ./web
ENV LANPARTY_WEB_PORT=8087
USER $APP_UID
EXPOSE 27750/udp 8087
ENTRYPOINT ["dotnet", "LanParty.Server.dll"]
