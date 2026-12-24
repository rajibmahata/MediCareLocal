# syntax=docker/dockerfile:1
# Build context: frontend/     Extra context "infra": infra/
FROM node:24-alpine AS build
WORKDIR /app
RUN npm install -g bun@1
COPY package.json bun.lock ./
RUN bun install --frozen-lockfile
COPY . .
RUN bun run build

FROM nginxinc/nginx-unprivileged:stable-alpine
COPY --from=infra nginx/frontend.conf /etc/nginx/conf.d/default.conf
# Only the web files. dist/server.cjs is the prototype server and must not be public.
COPY --from=build /app/dist/client /usr/share/nginx/html
EXPOSE 8080
