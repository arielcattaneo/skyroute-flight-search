# The frontend image: the production build, served by nginx, which also
# forwards /api to the API container (nginx.conf). The build context is this
# folder; compose.yaml at the root builds it.

FROM node:24-alpine AS build
WORKDIR /src

# Install from the lockfile alone first, so the packages layer is reused until
# the dependencies change.
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY . .
RUN npm run build

# The unprivileged variant runs as a non-root user and listens on port 8080.
FROM nginxinc/nginx-unprivileged:1.30-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /src/dist/skyroute-web/browser /usr/share/nginx/html
EXPOSE 8080
