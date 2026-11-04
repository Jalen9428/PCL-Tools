# PCL Tools 官网（静态站）

一个纯静态页面，没有构建步骤、没有框架、没有外部字体和 CDN 依赖：`index.html` + `assets/` + `download/`。

## 目录

```text
site\
├─ index.html            页面本体
├─ version.json          给客户端「检查更新」用
├─ README.md             本文件
├─ assets\
│  ├─ style.css          全部样式（含深浅色变量）
│  ├─ app.js             主题切换、进场观察、数字滚动、复制校验值
│  ├─ icon-256.png / icon-512.png / favicon.ico
│  └─ shot-main.png / shot-theme.png / shot-jrrp.png
└─ download\
   └─ PCL Tools.exe      下载按钮指向的文件
```

## 部署

把整个 `site` 目录拷到服务器，用 Nginx 指过去即可：

```nginx
server {
    listen 443 ssl http2;
    server_name pt.laijalen.cn;

    root /var/www/pt.laijalen.cn;
    index index.html;

    # 证书用 Let's Encrypt 即可：certbot --nginx -d pt.laijalen.cn
    ssl_certificate     /etc/letsencrypt/live/pt.laijalen.cn/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/pt.laijalen.cn/privkey.pem;

    # 静态资源长缓存；index / version.json 不缓存，避免发版后仍看到旧版本
    location ~* \.(css|js|png|ico)$ {
        expires 7d;
        add_header Cache-Control "public";
    }
    location = /version.json {
        add_header Cache-Control "no-store";
    }
    location = /index.html {
        add_header Cache-Control "no-cache";
    }
}

server {
    listen 80;
    server_name pt.laijalen.cn;
    return 301 https://$host$request_uri;
}
```

客户端用的是 `https://pt.laijalen.cn/version.json` 与 `https://pt.laijalen.cn/download/PCL%20Tools.exe`，所以**必须上 HTTPS**，且路径要保持 `download/`！文件名里带空格，链接里写成 `PCL%20Tools.exe`。

> 如果放在子路径下（例如 `https://example.com/pcltools/`），`PclWpf.cs` 里的 `UpdateKit.Site` 常量需要一起改。

## 发版清单

1. 编译新 exe（见 `..\README.md` 第九节），替换 `download\PCL Tools.exe`；
2. 改 `version.json`：`version`、`date`、`notes`（`notes` 是字符串数组，客户端会用「 · 」拼起来）；
3. 改 `index.html`：
   - hero 区的「下载 x.y.z.w」按钮文字；
   - 更新日志章节新增一条；
   - 下载区的版本号、文件大小、`id="hash"` 里的 SHA-256；
4. 需要换截图时替换 `assets\shot-*.png`（建议 898px 宽，先用 `?static=1` 打开页面截图，再裁掉底部日志区）。

查当前 exe 的校验值：

```powershell
Get-FileHash 'download\PCL Tools.exe' -Algorithm SHA256 | Select-Object -ExpandProperty Hash
```

## 页面上的几个开关

| 参数 | 作用 |
| --- | --- |
| `?theme=light` / `?theme=dark` / `?theme=auto` | 强制指定配色（优先于 `localStorage`） |
| `?static=1` | 跳过所有进场动画与数字滚动，直接显示终态 |

两个参数都只读地址栏、不写存储，适合做分享链接或截图。

## 改动时注意

- 颜色都在 `style.css` 顶部的 CSS 变量里，深色两份（`:root[data-theme="dark"]` 与 `@media (prefers-color-scheme: dark)` 下的 `[data-theme="auto"]`），**改一处要同步另一处**。
- 进场动效靠 `.rise`（首屏，`--d` 控制延迟）和 `.reveal`（滚动到视口时由 `IntersectionObserver` 加 `.is-in`）；新增区块记得给 `.reveal`。
- 统计数字用 `data-count="12"`，HTML 里写终态数字作为兜底，动画由 JS 从 0 滚上去。
- 下载按钮不要写成绝对路径 `https://…`，用相对路径 `download/PCL%20Tools.exe`，换域名时不用改页面。
