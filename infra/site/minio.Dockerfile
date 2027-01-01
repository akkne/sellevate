FROM golang:1.24.13-bookworm AS build
RUN git init /src && git -C /src fetch --depth 1 https://github.com/minio/minio.git 07c3a429bfed433e49018cb0f78a52145d4bedeb && git -C /src checkout --detach FETCH_HEAD
WORKDIR /src
RUN CGO_ENABLED=0 go build -trimpath -ldflags="$(go run buildscripts/gen-ldflags.go)" -o /minio .

FROM alpine:3.22
RUN apk add --no-cache ca-certificates && mkdir -p /data && chown 1000:1000 /data
COPY --from=build /minio /usr/local/bin/minio
ENV HOME=/tmp
USER 1000:1000
ENTRYPOINT ["/usr/local/bin/minio"]
