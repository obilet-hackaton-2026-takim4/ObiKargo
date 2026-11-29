# syntax=docker/dockerfile:1
# ObiKargo yönetim paneli imajı. Build bağlamı: ./admin  (docker build -t obikargo-admin ./admin)

# ---- build ----
FROM node:22-alpine AS build
WORKDIR /app

# Katman önbelleği için önce yalnızca bağımlılık dosyaları.
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund

COPY . .
RUN npm run build

# ---- runtime ----
FROM nginx:1.31-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
