# ClassFlow

A simple website to track and log my lesson details.

## Development

```
dotnet run    # run locally, the database is created in Database/
dotnet test   # run the tests
```

## Deployment

`docker-compose.yml` runs the published `castawaypirate/classflow:latest` image, which is built for arm64 (the Raspberry Pi). It does not build this checkout, so don't use `docker compose up --build` here.

```
# build and push the image
docker buildx build --platform linux/arm64 -t castawaypirate/classflow:latest --push .

# then on the Pi
docker compose pull
docker compose up -d
```

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details. 
