FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY . .
RUN dotnet publish src/backend/IdentityPlatform.AuthServer/IdentityPlatform.AuthServer.csproj -c Release -o /publish/issuer -p:RestoreLockedMode=true
RUN dotnet publish src/backend/IdentityPlatform.Admin.Bff/IdentityPlatform.Admin.Bff.csproj -c Release -o /publish/bff -p:RestoreLockedMode=true
RUN dotnet publish src/backend/IdentityPlatform.Admin.Api/IdentityPlatform.Admin.Api.csproj -c Release -o /publish/api -p:RestoreLockedMode=true
RUN dotnet publish src/backend/IdentityPlatform.Worker/IdentityPlatform.Worker.csproj -c Release -o /publish/worker -p:RestoreLockedMode=true
RUN dotnet publish src/migrations/IdentityPlatform.Migrator/IdentityPlatform.Migrator.csproj -c Release -o /publish/migrator -p:RestoreLockedMode=true

RUN dotnet publish src/samples/IdentityPlatform.Sample.Client/IdentityPlatform.Sample.Client.csproj -c Release -o /publish/sample-client -p:RestoreLockedMode=true
RUN dotnet publish src/samples/IdentityPlatform.Sample.Api/IdentityPlatform.Sample.Api.csproj -c Release -o /publish/sample-api -p:RestoreLockedMode=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS issuer
WORKDIR /app
COPY --from=build /publish/issuer .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.AuthServer.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS bff
WORKDIR /app
COPY --from=build /publish/bff .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Admin.Bff.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS api
WORKDIR /app
COPY --from=build /publish/api .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Admin.Api.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS worker
WORKDIR /app
COPY --from=build /publish/worker .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Worker.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS migrator
WORKDIR /app
COPY --from=build /publish/migrator .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Migrator.dll"]

FROM migrator AS initializer
COPY --chmod=0555 scripts/local-demo/register.sh /app/register.sh
ENTRYPOINT ["sleep", "infinity"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS sample-client
WORKDIR /app
COPY --from=build /publish/sample-client .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Sample.Client.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS sample-api
WORKDIR /app
COPY --from=build /publish/sample-api .
USER $APP_UID
ENTRYPOINT ["dotnet", "IdentityPlatform.Sample.Api.dll"]
