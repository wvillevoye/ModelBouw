# Werkt op gewone computers (amd64) en op de Raspberry Pi 4/5 (arm64).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS bouw
WORKDIR /src
COPY Treinbaan.Kern/Treinbaan.Kern.csproj Treinbaan.Kern/
COPY Treinbaan/Treinbaan.csproj Treinbaan/
RUN dotnet restore Treinbaan/Treinbaan.csproj
COPY Treinbaan.Kern/ Treinbaan.Kern/
COPY Treinbaan/ Treinbaan/
# De app draait niet als root: zorg dat hij alle bestanden mag lezen, hoe de rechten in de bronmap ook staan.
RUN dotnet publish Treinbaan/Treinbaan.csproj -c Release --no-restore -o /uit && chmod -R a+rX /uit

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=bouw /uit .
RUN mkdir -p /app/data && chown -R $APP_UID /app/data
USER $APP_UID
EXPOSE 8080
VOLUME /app/data
# Zonder curl of wget: die zitten niet in dit image.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && grep -q '\"status\":\"ok\"' <&3"]
ENTRYPOINT ["dotnet", "Treinbaan.dll"]
