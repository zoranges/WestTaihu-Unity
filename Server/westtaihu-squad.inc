    location = /westtaihu/squad/v8 {
        limit_req zone=squad_join burst=16 nodelay;
        limit_req_status 429;
        limit_conn squad_users 16;
        limit_conn_status 429;
        access_log off;
        proxy_pass http://127.0.0.1:31708;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
        proxy_set_header Cookie "";
        proxy_set_header Authorization "";
        proxy_connect_timeout 3s;
        proxy_read_timeout 30s;
        proxy_send_timeout 12s;
        proxy_buffering off;
    }
    location = /westtaihu/squad/health {
        access_log off;
        limit_req zone=squad_join burst=10 nodelay;
        proxy_set_header Cookie "";
        proxy_set_header Authorization "";
        proxy_pass http://127.0.0.1:31708;
        add_header Cache-Control "no-store";
    }
