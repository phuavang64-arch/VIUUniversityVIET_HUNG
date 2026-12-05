# DEPLOY.md — Triển khai VIUUniversity

## 1) Yêu cầu môi trường
- .NET 10 runtime/SDK (dự án target `net10.0`).
- MySQL 8.x (Pomelo provider, `MySqlServerVersion 8.0.36`).
- Reverse proxy (Nginx/Apache/Caddy) khuyến nghị để terminate HTTPS.

## 2) Biến môi trường / cấu hình bắt buộc (Production)

Không hardcode secret trong source hoặc `appsettings.json`.

### Bắt buộc
- `ConnectionStrings__DefaultConnection`
  - Ví dụ: `Server=<host>;Port=3306;Database=VIUUniversityDB;Uid=<user>;Pwd=<password>;SslMode=Required;`
- `SeedAdmin__Email`
- `SeedAdmin__Password` (mật khẩu mạnh; chỉ dùng để tạo admin lần đầu khi DB chưa có tài khoản)
- `SeedAdmin__FullName` (tuỳ chọn)

### Khuyến nghị
- `ASPNETCORE_ENVIRONMENT=Production`
- `ASPNETCORE_URLS=http://0.0.0.0:8080` (hoặc biến `PORT` do nền tảng cung cấp)
- `AllowedHosts=viu.edu.vn;www.viu.edu.vn` (cấu hình đúng domain thật)

### Chat/AI (tuỳ chọn)
- `Chat__Provider` (`gemini` / `openai` / `openai-compatible` / `anthropic` / `none`)
- `Chat__ApiKey`
- `Chat__BaseUrl` (nếu dùng endpoint tương thích)
- `Chat__Model`

> Không đặt API key trong code hoặc commit vào git.

## 3) Database & migration
- Ứng dụng tự chạy migration khi startup (`DatabaseInitializer.InitializeAsync`).
- `DatabaseInitializer` có cơ chế "legacy adoption": nếu DB cũ có bảng nhưng chưa có `__EFMigrationsHistory`, nó sẽ stamp baseline migration rồi mới apply migration mới.
- Không dùng `EnsureCreated`/SQL thủ công ngoài migration.
- Trước khi deploy bản có migration mới: **backup DB**.

Lệnh thủ công (khi cần):
```bash
dotnet ef database update --project VIUUniversity.csproj
```

## 4) Chạy local (Development)
```bash
dotnet restore
dotnet run --project VIUUniversity.csproj
```
Development đọc `appsettings.Development.json` (đã bị gitignore) hoặc fallback local MySQL mặc định trong code (chỉ Development).

## 5) Build / test
```bash
dotnet restore
dotnet build VIUUniversity.slnx -c Release
dotnet test VIUUniversity.slnx -c Release
```

## 6) Publish trực tiếp (không Docker)
```bash
dotnet publish VIUUniversity.csproj -c Release -o ./publish
ASPNETCORE_ENVIRONMENT=Production \
ConnectionStrings__DefaultConnection='...' \
SeedAdmin__Email='...' \
SeedAdmin__Password='...' \
dotnet ./publish/VIUUniversity.dll
```

## 7) Docker
Build:
```bash
docker build -t viu-university:latest .
```

Run (ví dụ):
```bash
docker run -d --name viu-university --restart unless-stopped \
  -p 127.0.0.1:8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection='Server=host.docker.internal;Port=3306;Database=VIUUniversityDB;Uid=...;Pwd=...;' \
  -e SeedAdmin__Email='admin@viu.edu.vn' \
  -e SeedAdmin__Password='ChangeMe_StrongPassword!' \
  -e AllowedHosts='viu.edu.vn;www.viu.edu.vn' \
  -e ForwardedHeaders__TrustContainerProxy=true \
  -v viu_uploads:/app/wwwroot/uploads \
  viu-university:latest
```

## 8) Reverse proxy / HTTPS
- Ứng dụng đã bật `UseForwardedHeaders` (X-Forwarded-For/X-Forwarded-Proto), `UseHttpsRedirection`, `UseHsts` (non-Development).
- Chỉ bind port app trên loopback (`127.0.0.1:8080`) để mọi traffic bắt buộc đi qua Nginx, tránh client giả mạo `X-Forwarded-For` trực tiếp.
- Trên Nginx, cần forward headers và cho phép upload PDF tối đa 20 MB:
```nginx
client_max_body_size 25M;
proxy_set_header Host $host;
proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
proxy_set_header X-Forwarded-Proto $scheme;
```
- Nếu app chỉ nhận HTTP nội bộ (sau proxy TLS), giữ proxy là điểm terminate HTTPS.

## 9) Lưu trữ file upload (quan trọng)
- Hiện tại upload ảnh/PDF được lưu local tại `wwwroot/uploads/` và phục vụ qua static files.
- Trên hosting/container có filesystem ephemeral, thư mục này **sẽ mất khi redeploy/restart** nếu không gắn volume.
- Phương án tối thiểu khi deploy: mount volume/persistent disk vào `/app/wwwroot/uploads`.
- Phương án bền vững khuyến nghị: chuyển sang object storage (S3-compatible/Azure Blob) và lưu URL/metadata trong DB; giữ `wwwroot/uploads` chỉ cho dev.

## 10) Kiểm tra sau deploy
- `GET /` trả 200.
- Đăng nhập admin hoạt động (`/tai-khoan/dang-nhap`).
- Upload ảnh/PDF trong admin hoạt động và file vẫn còn sau restart/redeploy.
- Form liên hệ/đăng ký tuyển sinh lưu DB, rate limit hoạt động.
- Kiểm tra HTTPS redirect/HSTS và header `X-Forwarded-*` từ proxy.
