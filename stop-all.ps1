Write-Host "🛑 Đang tắt các dịch vụ .NET (order-api, kitchen-worker, notification-service)..." -ForegroundColor Yellow
Get-Process -Name "dotnet" -ErrorAction SilentlyContinue | Stop-Process -Force

Write-Host "🐳 Đang dừng Docker Compose (PostgreSQL & RabbitMQ)..." -ForegroundColor Cyan
docker-compose down

Write-Host "✅ Đã tắt sạch toàn bộ hệ thống!" -ForegroundColor Green
