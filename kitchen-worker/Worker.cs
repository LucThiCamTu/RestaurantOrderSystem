using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Kitchen.Worker;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;
    private readonly HttpClient _httpClient;
    private IConnection? _connection;
    private IModel? _channel;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
        _httpClient = new HttpClient { BaseAddress = new Uri("http://localhost:5262") };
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

                _channel.QueueDeclare(queue: "kitchen_orders", durable: true, exclusive: false, autoDelete: false, arguments: null);
                _channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

                _logger.LogInformation("👨‍🍳 [Kitchen Worker] Đã kết nối RabbitMQ. Đang chờ đơn hàng mới...");

                var consumer = new EventingBasicConsumer(_channel);
                consumer.Received += async (model, ea) =>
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

                        _logger.LogInformation("🔔 [Bếp nhận đơn #{OrderId}] {Customer} đặt {Qty}x {Dish}", orderId, customer, qty, dish);

                        await Task.Delay(2000, stoppingToken);

                        var res = await _httpClient.PutAsJsonAsync($"/api/orders/{orderId}/status", new { Status = "Cooking" }, stoppingToken);
                        if (res.IsSuccessStatusCode)
                        {
                            _logger.LogInformation("🔥 [Bếp đang nấu] Đơn #{OrderId} ({Dish}) đã chuyển sang trạng thái Cooking!", orderId, dish);
                        }

                        _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Lỗi xử lý đơn hàng tại bếp.");
                        _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: true);
                    }
                };

                _channel.BasicConsume(queue: "kitchen_orders", autoAck: false, consumer: consumer);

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
        _httpClient.Dispose();
        base.Dispose();
    }
}