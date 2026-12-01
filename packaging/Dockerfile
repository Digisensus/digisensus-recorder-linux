ARG BASE=debian:13-slim
FROM ${BASE}
RUN apt-get update \
    && apt-get install -y --no-install-recommends squashfs-tools \
    && rm -rf /var/lib/apt/lists/*
