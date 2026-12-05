# Build context: repository root
#   docker build -f src/RepFinance.Api/Dockerfile -t divo .
# One image: the API, serving the built Vue frontend from wwwroot (same address, first-party cookie).

FROM node:22-alpine AS web
WORKDIR /web
COPY web/package*.json ./
RUN if [ -f package-lock.json ]; then npm ci; else npm install; fi
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only project files first so "restore" is cached between builds
COPY Directory.Build.props Directory.Packages.props ./
COPY src/RepFinance.Domain/RepFinance.Domain.csproj src/RepFinance.Domain/
COPY src/RepFinance.Application/RepFinance.Application.csproj src/RepFinance.Application/
COPY src/RepFinance.Infrastructure/RepFinance.Infrastructure.csproj src/RepFinance.Infrastructure/
COPY src/RepFinance.Api/RepFinance.Api.csproj src/RepFinance.Api/
RUN dotnet restore src/RepFinance.Api/RepFinance.Api.csproj

COPY src/ src/
RUN dotnet publish src/RepFinance.Api/RepFinance.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# Render injects PORT; ASP.NET Core reads ASPNETCORE_HTTP_PORTS
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
COPY --from=web /web/dist ./wwwroot
USER $APP_UID
ENTRYPOINT ["dotnet", "RepFinance.Api.dll"]
