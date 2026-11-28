FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY . .
RUN dotnet restore RodongSinmunUnspun.sln
RUN dotnet build -c Release --no-restore RodongSinmunUnspun.sln

FROM build AS publish-trainer
RUN dotnet publish src/RodongSinmunUnspun.Trainer/RodongSinmunUnspun.Trainer.csproj -c Release -o /app/trainer --no-build

FROM build AS publish-api
RUN dotnet publish src/RodongSinmunUnspun/RodongSinmunUnspun.csproj -c Release -o /app/api --no-build

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS api
WORKDIR /app
COPY --from=publish-api /app/api .
EXPOSE 8080
ENTRYPOINT ["dotnet", "RodongSinmunUnspun.dll"]

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS trainer
WORKDIR /app
COPY --from=publish-trainer /app/trainer .
ENTRYPOINT ["dotnet", "RodongSinmunUnspun.Trainer.dll"]