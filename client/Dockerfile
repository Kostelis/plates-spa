FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx:1.30-alpine
# openssl for the self-signed certificate; the script runs at container start, so the key is never baked into the image.
RUN apk add --no-cache openssl
COPY create-certificate.sh /docker-entrypoint.d/40-create-certificate.sh
RUN chmod +x /docker-entrypoint.d/40-create-certificate.sh
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/plates/browser /usr/share/nginx/html
