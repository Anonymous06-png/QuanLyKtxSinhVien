using System.Globalization;

namespace Ktx.TV3;

// Nhập lượng sử dụng của kỳ này trực tiếp trên hóa đơn, không hiển thị chỉ số cũ/mới.
internal sealed class RoomInvoiceDialog : BillingDialog
{
    private readonly ComboBox _room = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker _period = new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "MM/yyyy", ShowUpDown = true,
        MinDate = new DateTime(2000,1,1), MaxDate = new DateTime(2100,12,31)
    };
    private readonly NumericUpDown _electricity = Number(), _water = Number(), _rent = Number();
    private readonly NumericUpDown _electricityRate = Number(3500), _waterRate = Number(15000);
    private readonly Label _total = Tv3Theme.Label("",14,true);
    private readonly Label _note = Tv3Theme.Label("",10,false,Tv3Theme.Muted);
    private readonly List<BillingRoom> _rooms;
    private readonly List<MeterRow> _meters;
    public string Room => _room.Text;
    public string Period => _period.Value.ToString("yyyy-MM",CultureInfo.InvariantCulture);
    public long Electricity => (long)_electricity.Value;
    public long Water => (long)_water.Value;
    public long Rent => (long)_rent.Value;
    public long ElectricityRate => (long)_electricityRate.Value;
    public long WaterRate => (long)_waterRate.Value;

    public RoomInvoiceDialog(List<BillingRoom> rooms,List<MeterRow> meters,string room,string period)
        : base("Lập hóa đơn phòng, điện và nước")
    {
        _rooms = rooms; _meters = meters;
        Field("MaPhong","Phòng",_room); Field("Ky","Kỳ hạn",_period);
        Field("SoDien","Điện sử dụng (kWh)",_electricity); Field("SoNuoc","Nước sử dụng (m³)",_water);
        Field("TienPhong","Tiền phòng (đ)",_rent); Field("DonGiaDien","Đơn giá điện (đ/kWh)",_electricityRate);
        Field("DonGiaNuoc","Đơn giá nước (đ/m³)",_waterRate); Info("Tổng cộng",_total); Info("",_note);
        Finish();
        if (DateTime.TryParseExact(period,"yyyy-MM",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)
            && date >= _period.MinDate && date <= _period.MaxDate) _period.Value = date;
        foreach (var r in rooms) _room.Items.Add(r.MaPhong);
        _room.SelectedIndexChanged += (_, _) => { _rent.Value = Math.Clamp(_rooms.First(x=>x.MaPhong==Room).GiaThue,0,BillingBus.MaxMoney); FillUsage(); };
        _period.ValueChanged += (_, _) => FillUsage();
        foreach (var box in new[] { _electricity,_water,_rent,_electricityRate,_waterRate })
            box.ValueChanged += (_, _) => UpdateTotal();
        if (rooms.Count > 0) _room.SelectedIndex = Math.Max(0,rooms.FindIndex(x=>x.MaPhong==room));
        UpdateTotal();
    }
    protected override void ValidateInput() => BillingBus.ValidateInvoiceInput(Room,Period,Electricity,Water,Rent,ElectricityRate,WaterRate);
    private void FillUsage()
    {
        var existing = _meters.FirstOrDefault(x=>x.MaPhong==Room && x.Ky==Period);
        _electricity.Value = existing?.SoDien ?? 0; _water.Value = existing?.SoNuoc ?? 0;
        _electricity.Enabled = _water.Enabled = existing == null;
        _note.Text = existing == null ? "Nhập lượng điện/nước sử dụng của kỳ này." : "Đã có lượng sử dụng kỳ này; dùng để lập hóa đơn.";
        UpdateTotal();
    }
    private void UpdateTotal() => _total.Text = $"{_rent.Value + _electricity.Value * _electricityRate.Value + _water.Value * _waterRate.Value:N0} đ";
}
