namespace Qresto.ViewModels;

// Nut thao tac nho tren man hinh nhan vien (dung voi partial _Nut)
public class ActionButton
{
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "";
    public object Id { get; set; } = 0;
    public int? Version { get; set; }
    public string Label { get; set; } = "";
    public string Css { get; set; } = "btn-outline-secondary";

    // Hien hop nhap noi dung truoc khi gui, gia tri dien vao input ten PromptField
    public string? Prompt { get; set; }
    public string PromptField { get; set; } = "reason";
    public string? Confirm { get; set; }

    public Dictionary<string, string> Extra { get; set; } = new();
}
