
# Restaurant Order System

## 1. Giới thiệu

Restaurant Order System là hệ thống đặt món và xử lý tại bếp.

Dự án hỗ trợ khách hàng đặt món trực tuyến, quản lý đơn hàng và theo dõi quá trình xử lý món ăn tại bếp.

## 2. Mục tiêu

- Xây dựng hệ thống đặt món trực tuyến.
- Quản lý thông tin món ăn.
- Tiếp nhận và xử lý đơn hàng.
- Theo dõi trạng thái đơn hàng.
- Tích hợp RabbitMQ để xử lý hàng đợi.
- Gửi thông báo trạng thái đơn hàng theo thời gian thực.

## 3. Công nghệ sử dụng

- Node.js
- Express.js
- HTML
- CSS
- JavaScript
- PostgreSQL
- RabbitMQ
- Socket.IO
- Docker
- GitHub

## 4. Cấu trúc dự án

- client: Giao diện người dùng.
- order-api: Backend API.
- database: Cơ sở dữ liệu.
- kitchen-worker: Dịch vụ xử lý tại bếp.
- notification-service: Dịch vụ thông báo.

## 5. Tiến độ thực hiện

- [x] Tuần 1: Khởi tạo dự án.
- [x] Tuần 2: Xây dựng cơ sở dữ liệu và Menu API.
- [x] Tuần 3: Xây dựng chức năng đặt món.
- [x] Tuần 4: Tích hợp RabbitMQ.
- [x] Tuần 5: Xây dựng Kitchen Worker.
- [x] Tuần 6: Quản lý trạng thái đơn hàng.
- [x] Tuần 7: Thông báo thời gian thực.
- [ ] Tuần 8: Kiểm thử và Docker.
- [ ] Tuần 9: Hoàn thiện dự án.

## 6. Tác giả

Đề tài 04 - Hệ thống đặt món và xử lý tại bếp.

## Kiến trúc hệ thống (Microservices)
| Thành phần | Công nghệ | Vai trò |
| :--- | :--- | :--- |
| **`client/`** | HTML / CSS / JS (Modern Bistro) | Giao diện Tổng quan, Thực đơn phân trang, Đơn hàng & Bếp, Trạng thái hệ thống |
| **`order-api`** | .NET 10 Minimal API + PostgreSQL | Quản lý thực đơn, tạo đơn hàng, cập nhật trạng thái & phát sự kiện RabbitMQ |
| **`kitchen-worker`** | .NET Worker Service + RabbitMQ | Lắng nghe queue `kitchen_orders`, tự động nhận đơn và chuyển sang `Cooking` |
| **`notification-service`** | .NET Worker Service + RabbitMQ | Lắng nghe queue `order_notifications`, ghi log và thông báo trạng thái đơn theo thời gian thực |

## Chạy nhanh toàn bộ hệ thống
```powershell
# Khởi động Docker, 3 microservices và tự động mở giao diện web
.\run-all.ps1

# Tắt toàn bộ hệ thống sau khi demo xong
.\stop-all.ps1

