using Qresto.Models;

namespace Qresto.ViewModels;

public class PaymentSummary
{
    public DiningSession Session { get; set; } = null!;
    public string TableName { get; set; } = "";
    public List<OrderItem> Items { get; set; } = new();

    // Tam tinh: cac dong da xac nhan va con tinh tien
    public int Subtotal { get; set; }

    // Dong cho xac nhan, hien rieng cho khach thay, chua cong tien
    public int PendingTotal { get; set; }

    public int PaymentVersion { get; set; }

    // Ly do chua the xac nhan thu tien. Rong = duoc thu.
    public List<string> Blockers { get; set; } = new();

    public bool CanConfirm => Blockers.Count == 0;
}
