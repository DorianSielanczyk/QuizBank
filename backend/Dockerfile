FROM mcr.microsoft.com/dotnet/sdk:8.0

WORKDIR /src

COPY QuizBank.Api/QuizBank.Api.csproj QuizBank.Api/
RUN dotnet restore QuizBank.Api/QuizBank.Api.csproj

COPY QuizBank.Api/ QuizBank.Api/
WORKDIR /src/QuizBank.Api

ENV ASPNETCORE_URLS=http://+:5000
EXPOSE 5000

CMD ["dotnet", "run", "--no-launch-profile"]
