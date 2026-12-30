# The build context is the root of the repository, because the API and the app share a project.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
# First only the project files: the packages are then downloaded again only when these change.
COPY Directory.Build.props ./
COPY api/Ledenportaal.Shared/*.csproj api/Ledenportaal.Shared/
COPY app/Ledenportaal.App/*.csproj app/Ledenportaal.App/
RUN dotnet restore app/Ledenportaal.App
COPY api/Ledenportaal.Shared api/Ledenportaal.Shared
COPY app/Ledenportaal.App app/Ledenportaal.App
RUN dotnet publish app/Ledenportaal.App --no-restore --output /out && find /out -name '*.br' -delete

COPY app/nginx.conf /out/
RUN hash=$(perl -0777 -ne 'print $1 if /<script type="importmap">(.*?)<\/script>/s' /out/wwwroot/index.html | openssl dgst -sha256 -binary | base64) \
    && sed -i "s|IMPORT_MAP_HASH|$hash|" /out/nginx.conf

FROM nginxinc/nginx-unprivileged:1.30-alpine
COPY --from=build /out/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /out/wwwroot /usr/share/nginx/html
USER root
RUN chmod a+r /etc/nginx/conf.d/default.conf && chmod -R a+rX /usr/share/nginx/html
USER nginx
EXPOSE 8080
HEALTHCHECK --interval=5s --timeout=4s --start-period=30s --retries=5 CMD ["curl", "--fail", "--silent", "--output", "/dev/null", "http://localhost:8080/"]
