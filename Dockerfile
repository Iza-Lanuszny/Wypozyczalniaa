FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Wypozyczalnia.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV PORT=8080
EXPOSE 8080
# Wymagane: MONGODB_URI (np. MongoDB Atlas). Opcjonalnie: ADMIN_API_KEY
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT} dotnet Wypozyczalnia.dll"]
