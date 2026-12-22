# syntax=docker/dockerfile:1
# Клиент MARS: production SPA image, served by nginx.
#
# Dependencies are installed once in the shared stage; production ships only
# nginx + built assets. Development uses the same static image.

FROM node:24-alpine AS dependencies
WORKDIR /ui/ClientApp

COPY src/MARS.ClientUi/package.json src/MARS.ClientUi/yarn.lock src/MARS.ClientUi/.yarnrc.yml ./

RUN --mount=type=cache,target=/root/.yarn/berry/cache \
    --mount=type=cache,target=/root/.cache/node/corepack \
    if ! command -v corepack >/dev/null 2>&1; then \
        npm install --global corepack@0.36.0; \
    fi \
    && corepack enable \
    && corepack yarn install --immutable

FROM dependencies AS build
COPY ["src/MARS.ClientUi/", "./"]
RUN corepack yarn build

FROM nginxinc/nginx-unprivileged:alpine AS final
ARG MARS_BUILD_INPUTS_HASH=
LABEL mars.build.inputs=$MARS_BUILD_INPUTS_HASH

COPY ["infrastructure/nginx/client-ui.conf", "/etc/nginx/conf.d/default.conf"]
COPY --from=build /ui/ClientApp/dist /usr/share/nginx/html

EXPOSE 8080

# nginx-unprivileged (alpine) даёт busybox-wget; curl в образе нет.
HEALTHCHECK --interval=10s --timeout=5s --retries=12 --start-period=10s \
    CMD wget --spider -q http://127.0.0.1:8080/healthz || exit 1

STOPSIGNAL SIGQUIT
CMD ["nginx", "-g", "daemon off;"]
