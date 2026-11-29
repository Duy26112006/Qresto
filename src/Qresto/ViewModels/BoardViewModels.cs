using Qresto.Models;

namespace Qresto.ViewModels;

public class TableCard
{
    public DiningTable Table { get; set; } = null!;
    public DiningSession? Session { get; set; }
    public int WaitingConfirm { get; set; }
    public int ReadyToServe { get; set; }
    public int OpenRequests { get; set; }
    public int Subtotal { get; set; }
}

public class WaiterBoard
{
    public List<OrderItem> WaitingConfirm { get; set; } = new();
    public List<OrderItem> ReadyToServe { get; set; } = new();
    public List<OrderItem> Incidents { get; set; } = new();
    public List<CancelRequest> CancelRequests { get; set; } = new();
    public List<SupportRequest> SupportRequests { get; set; } = new();
    public List<DiningSession> WaitingPayment { get; set; } = new();
}

public class KitchenBoard
{
    public List<OrderItem> Waiting { get; set; } = new();
    public List<OrderItem> Cooking { get; set; } = new();
    public List<OrderItem> Ready { get; set; } = new();
    public List<MenuItem> MenuItems { get; set; } = new();
}

public class SessionDetail
{
    public DiningSession Session { get; set; } = null!;
    public List<Order> Orders { get; set; } = new();
    public List<SupportRequest> SupportRequests { get; set; } = new();
    public List<ActivityLog> Logs { get; set; } = new();
    public PaymentSummary Payment { get; set; } = null!;
}
