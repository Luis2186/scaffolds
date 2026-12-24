# syntax=docker/dockerfile:1

# One image for the whole application: the API, with the frontend in its wwwroot.
# The images are pinned as in the templates they come from. Dependabot moves them.
FROM node:24-alpine@sha256:deb5d6677935319519001805859a80efb24b45a7e9e291f574809f3b938eba6f AS frontend
WORKDIR /source/frontend
RUN npm install --global corepack@latest && corepack enable
# The manifests first, so that this layer is reused until a dependency changes.
COPY frontend/package.json frontend/pnpm-lock.yaml frontend/pnpm-workspace.yaml frontend/.npmrc ./
RUN pnpm install --frozen-lockfile
COPY frontend/ ./
RUN pnpm build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /source/backend
COPY backend/.editorconfig backend/global.json backend/Directory.Build.props backend/Directory.Packages.props backend/BannedSymbols.txt ./
COPY backend/src/ src/
COPY --from=frontend /source/frontend/dist /source/frontend/dist
RUN dotnet publish src/App.Template.Api/App.Template.Api.csproj -c Release -o /app -p:BuildFrontend=false -p:OpenApiGenerateDocumentsOnBuild=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=backend /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "App.Template.Api.dll"]
