# The format is in dev.conf and prod.conf.template.
access_log /var/log/nginx/access.log no_query;

# Paths are passed through unchanged, so the API sees /api/v1/...
# Docker DNS is asked again every 10 seconds, so a restarted container is found.
resolver 127.0.0.11 valid=10s;
client_max_body_size 6m;

proxy_http_version 1.1;
proxy_set_header Host $host;
proxy_set_header X-Real-IP $remote_addr;
# Replaces the header instead of adding to it, so a caller cannot fake an address.
proxy_set_header X-Forwarded-For $remote_addr;
proxy_set_header X-Forwarded-Proto $scheme;
# The API makes its own trace ids. A caller must not choose the id that goes into the audit log.
proxy_set_header traceparent "";

location /api/ {
    set $api_upstream http://api:8080;
    proxy_pass $api_upstream;
    proxy_read_timeout 30s;
}

# Certificates of doctors. They pass through without a temporary file, because that would not be encrypted.
location ~ ^/api/v1/(clinic|admin)/doctors/[^/]+/certificate$ {
    set $api_upstream http://api:8080;
    proxy_pass $api_upstream;
    proxy_read_timeout 30s;
    proxy_request_buffering off;
    proxy_max_temp_file_size 0;
}

location / {
    set $web_upstream http://frontend:8080;
    proxy_pass $web_upstream;
}
