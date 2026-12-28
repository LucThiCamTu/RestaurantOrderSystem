Write-Host "🚀 Đang khởi động Docker (PostgreSQL & RabbitMQ)..." -ForegroundColor Cyan
docker-compose up -d
Start-Sleep -Seconds 3

Write-Host "🌐 Đang khởi động Order API..." -ForegroundColor Green
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$PWD'; dotnet run --project order-api"

Write-Host "👨‍🍳 Đang khởi động Kitchen Worker..." -ForegroundColor Yellow
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$PWD'; dotnet run --project kitchen-worker"

Write-Host "📢 Đang khởi động Notification Service..." -ForegroundColor Magenta
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd '$PWD'; dotnet run --project notification-service"

Write-Host "✅ Đã khởi động xong toàn bộ hệ thống! Đang mở giao diện web..." -ForegroundColor Cyan
Start-Sleep -Seconds 4
Start-Process "$PWD\client\index.html"
