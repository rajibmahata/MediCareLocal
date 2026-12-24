# syntax=docker/dockerfile:1
# Build context: backend/     Targets: api, worker
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/MediCareLocal.Api \
 && dotnet restore src/MediCareLocal.Worker
RUN dotnet publish src/MediCareLocal.Api -c Release --no-restore -o /out/api \
 && dotnet publish src/MediCareLocal.Worker -c Release --no-restore -o /out/worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# hadolint ignore=DL3008
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/* \
 && mkdir -p /data/certificates \
 && chown "$APP_UID" /data/certificates
WORKDIR /app
USER $APP_UID

FROM runtime AS worker
COPY --from=build /out/worker .
ENTRYPOINT ["dotnet", "MediCareLocal.Worker.dll"]

FROM runtime AS api
COPY --from=build /out/api .
EXPOSE 8080
ENTRYPOINT ["dotnet", "MediCareLocal.Api.dll"]
