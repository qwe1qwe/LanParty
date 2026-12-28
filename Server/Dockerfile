# Dedicated Server für LAN PARTY. Build-Kontext ist der Projektordner, siehe compose.yml.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Assets/LanParty/Core Assets/LanParty/Core
COPY Assets/LanParty/Net Assets/LanParty/Net
COPY Assets/Plugins/LiteNetLib Assets/Plugins/LiteNetLib
COPY Server/Directory.Build.props Server/
COPY Server/LanParty.Shared Server/LanParty.Shared
COPY Server/LanParty.Server Server/LanParty.Server
RUN dotnet publish Server/LanParty.Server -c Release -o /app -p:UseAppHost=false -p:LanPartyFramework=net10.0

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 27750/udp
ENTRYPOINT ["dotnet", "LanParty.Server.dll"]
