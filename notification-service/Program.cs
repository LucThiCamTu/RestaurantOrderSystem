using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddHostedService<NotificationWorker>();

var host = builder.Build();
host.Run();

public class NotificationWorker : BackgroundService
{
    private readonly ILogger<NotificationWorker> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    public NotificationWorker(ILogger<NotificationWorker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var factory = new ConnectionFactory { HostName = "localhost", Port = 5672 };
                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();

                _channel.QueueDeclare(queue: "order_notifications", durable: true, exclusive: false, autoDelete: false, arguments: null);

                _logger.LogInformation("📢 [Notification Service] Đã kết nối RabbitMQ. Đang chờ thông báo trạng thái đơn...");

                var consumer = new EventingBasicConsumer(_channel);
                consumer.Received += (model, ea) =>
                {
                    var body = ea.Body.ToArray();
                    var message = Encoding.UTF8.GetString(body);

                    try
                    {
                        using var doc = JsonDocument.Parse(message);
                        var root = doc.RootElement;
                        int orderId = root.GetProperty("OrderId").GetInt32();
                        string customer = root.GetProperty("CustomerName").GetString() ?? "";
                        string dish = root.GetProperty("MenuItemName").GetString() ?? "";
                        int qty = root.GetProperty("Quantity").GetInt32();
                        string status = root.GetProperty("Status").GetString() ?? "";

                        string statusMsg = status switch
                        {
                            "Cooking" => $"🔥 Bếp đang chế biến {qty}x {dish} cho {customer}",
                            "Completed" => $"✅ MÓN ĐÃ XONG! Mời phục vụ mang {qty}x {dish} ra cho {customer}",
                            _ => $"ℹ️ Đơn #{orderId} của {customer} chuyển sang trạng thái: {status}"
                        };

                        _logger.LogInformation("📲 [THÔNG BÁO ĐƠN #{OrderId}] {Message}", orderId, statusMsg);
                        _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Lỗi xử lý thông báo.");
                        _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
                    }
                };

                _channel.BasicConsume(queue: "order_notifications", autoAck: false, consumer: consumer);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Chưa kết nối được RabbitMQ ({Msg}), thử lại sau 5 giây...", ex.Message);
                await Task.Delay(5000, stoppingToken);
            }
        }
    }

    public override void Dispose()
    {
        _channel?.Close();
        _connection?.Close();
        base.Dispose();
    }
}