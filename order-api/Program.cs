using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Order.API.Data;
using Order.API.Models;
using RabbitMQ.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (db.MenuItems.Count() <= 6)
    {
        var extraItems = new List<MenuItem>
        {
            new MenuItem { Name = "Bánh Xèo Miền Tây", Price = 45000, Category = "Khai vị", Description = "Vỏ giòn rụm nhân tôm thịt giá đỗ, kèm rau sống", IsAvailable = true },
            new MenuItem { Name = "Lẩu Thái Hải Sản", Price = 180000, Category = "Món chính", Description = "Nước lẩu chua cay đậm đà kèm tôm, mực, nghêu", IsAvailable = true },
            new MenuItem { Name = "Chè Khúc Bạch", Price = 28000, Category = "Tráng miệng", Description = "Khúc bạch phô mai béo ngậy kèm hạnh nhân rang", IsAvailable = true }
        };
        db.MenuItems.AddRange(extraItems);
        db.SaveChanges();
    }
}

app.UseCors();

app.MapGet("/api/health", () => Results.Ok(new
{
    success = true,
    message = "Restaurant Order System (.NET 10) đang hoạt động bình thường!",
    timestamp = DateTime.UtcNow
}));

app.MapGet("/menu", async (AppDbContext db, int page = 1, int pageSize = 3) =>
{
    if (page < 1) page = 1;
    if (pageSize < 1) pageSize = 3;

    var query = db.MenuItems.Where(m => m.IsAvailable).OrderBy(m => m.Id);
    var totalItems = await query.CountAsync();
    var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

    var items = await query
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync();

    return Results.Ok(new
    {
        items,
        currentPage = page,
        pageSize,
        totalItems,
        totalPages
    });
});

app.MapGet("/api/orders", async (AppDbContext db) =>
{
    var orders = await db.Orders
        .Include(o => o.MenuItem)
        .OrderByDescending(o => o.CreatedAt)
        .Select(o => new
        {
            o.Id,
            o.CustomerName,
            o.MenuItemId,
            MenuItemName = o.MenuItem != null ? o.MenuItem.Name : "Món không xác định",
            UnitPrice = o.MenuItem != null ? o.MenuItem.Price : 0,
            TotalPrice = (o.MenuItem != null ? o.MenuItem.Price : 0) * o.Quantity,
            o.Quantity,
            o.Status,
            o.CreatedAt
        })
        .ToListAsync();

    return Results.Ok(new { success = true, data = orders });
});

app.MapPost("/api/orders", async (AppDbContext db, CreateOrderRequest req) =>
{
    if (string.IsNullOrWhiteSpace(req.CustomerName) || req.MenuItemId <= 0 || req.Quantity <= 0)
    {
        return Results.BadRequest(new { success = false, message = "Vui lòng nhập đầy đủ tên khách/số bàn, món ăn và số lượng hợp lệ." });
    }

    var menuItem = await db.MenuItems.FindAsync(req.MenuItemId);
    if (menuItem == null || !menuItem.IsAvailable)
    {
        return Results.NotFound(new { success = false, message = "Món ăn không tồn tại hoặc đã hết." });
    }

    var newOrder = new OrderItem
    {
        CustomerName = req.CustomerName.Trim(),
        MenuItemId = req.MenuItemId,
        Quantity = req.Quantity,
        Status = "Pending",
        CreatedAt = DateTime.UtcNow
    };

    db.Orders.Add(newOrder);
    await db.SaveChangesAsync();

    bool publishedToQueue = false;
    try
    {
        var factory = new ConnectionFactory { HostName = "localhost", Port = 5672 };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.QueueDeclare(queue: "kitchen_orders", durable: true, exclusive: false, autoDelete: false, arguments: null);

        var orderEvent = new
        {
            OrderId = newOrder.Id,
            newOrder.CustomerName,
            MenuItemName = menuItem.Name,
            newOrder.Quantity,
            newOrder.Status,
            newOrder.CreatedAt
        };

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(orderEvent));
        var props = channel.CreateBasicProperties();
        props.Persistent = true;

        channel.BasicPublish(exchange: "", routingKey: "kitchen_orders", basicProperties: props, body: body);
        publishedToQueue = true;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Warning] Không thể gửi tin nhắn tới RabbitMQ: {ex.Message}");
    }

    return Results.Created($"/api/orders/{newOrder.Id}", new
    {
        success = true,
        message = publishedToQueue
            ? $"Đặt thành công {newOrder.Quantity}x {menuItem.Name} và đã chuyển xuống bếp!"
            : $"Đã lưu đơn {newOrder.Quantity}x {menuItem.Name} (RabbitMQ đang offline).",
        orderId = newOrder.Id,
        publishedToQueue
    });
});

app.MapPut("/api/orders/{id:int}/status", async (int id, AppDbContext db, UpdateOrderStatusRequest req) =>
{
    var validStatuses = new[] { "Pending", "Cooking", "Completed" };
    if (string.IsNullOrWhiteSpace(req.Status) || !validStatuses.Contains(req.Status))
    {
        return Results.BadRequest(new { success = false, message = "Trạng thái không hợp lệ (Pending, Cooking, Completed)." });
    }

    var order = await db.Orders
        .Include(o => o.MenuItem)
        .FirstOrDefaultAsync(o => o.Id == id);

    if (order == null)
    {
        return Results.NotFound(new { success = false, message = $"Không tìm thấy đơn hàng #{id}." });
    }

    order.Status = req.Status;
    await db.SaveChangesAsync();

    // Bắn thông báo sang RabbitMQ queue "order_notifications"
    try
    {
        var factory = new ConnectionFactory { HostName = "localhost", Port = 5672 };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.QueueDeclare(queue: "order_notifications", durable: true, exclusive: false, autoDelete: false, arguments: null);

        var notifyEvent = new
        {
            OrderId = order.Id,
            order.CustomerName,
            MenuItemName = order.MenuItem != null ? order.MenuItem.Name : "Món ăn",
            order.Quantity,
            order.Status,
            UpdatedAt = DateTime.UtcNow
        };

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(notifyEvent));
        var props = channel.CreateBasicProperties();
        props.Persistent = true;

        channel.BasicPublish(exchange: "", routingKey: "order_notifications", basicProperties: props, body: body);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Warning] Không thể gửi thông báo tới RabbitMQ: {ex.Message}");
    }

    return Results.Ok(new
    {
        success = true,
        message = $"Đã cập nhật đơn #{id} sang trạng thái {req.Status}.",
        orderId = order.Id,
        status = order.Status
    });
});

app.Run();

public record CreateOrderRequest(string CustomerName, int MenuItemId, int Quantity);
public record UpdateOrderStatusRequest(string Status);