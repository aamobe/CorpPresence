using CorpPresence;
using CorpPresence.UI;
int passed = 0, failed = 0;
void Check(string name, Action test) { try { SaveSlot.CurrentStore = new PlayerStore(); CorpState.Current = new CorpState(SaveSlot.CurrentStore); GameResources.Ready = true; GameResources.Generation++; Goods.Factory = () => new GameItem(); StoreStation.Day = 1; GraphUtils.Stacking=false; GraphUtils.IgnoreDeclaredLimit=false; test(); passed++; Console.WriteLine("PASS " + name); } catch(Exception e) { failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }
void Assert(bool value, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) { if(!value) throw new Exception($"assertion at line {line}"); }
Check("Cen keeps one starter choice, ships only the remainder and supplies an actual 24-charge cell", () =>
{
    var session = StoreSession.Capture();
    var state = CorpState.Current.Workshop;
    PlayerStore.Placed.Clear();
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { backInvinvElement = counter };
    Assert(CenSupplies.Kit("salvage").Contents.SequenceEqual(new[] { "scrap_metal", "@salvage_electronics", "@spent_lining" }));
    Assert(CenSupplies.Kit("glass").Quote(1.9) == 30 && CenSupplies.Kit("metal").Quote(1.9) == 45);
    Assert(CenSupplies.All.Single(entry => entry.Id == "@powder_classifier").Quote(1.9) == 220);
    Assert(CenSupplies.All.Take(6).Select(entry => entry.Quote(1.9)).SequenceEqual(new[] { 30, 45, 55, 20, 16, 65 }));
    CenStarterKit.Claim("glass", session);
    Assert(state.CenKit == "glass" && state.CenKitRemaining == 4 && counter.childItems.Count == 0);
    CenStarterKit.Claim("metal", session);
    Assert(state.CenKit == "glass" && state.CenKitRemaining == 4);
    counter.HasCrateSlot = true;
    Goods.Factory = () => new GameItem { identifier = "empty_beer_bottle" };
    GraphUtils.Capacity = 2;
    string saved = null;
    int saves = 0;
    counter.AfterAttach = () =>
    {
        void Save() { saves++; saved = System.Text.Json.JsonSerializer.Serialize(state); }
        if (!CompanyTransaction.DeferSave(SaveSlot.CurrentStore, Save)) Save();
        throw new InvalidOperationException("after native attachment");
    };
    CenStarterKit.Claim("glass", session);
    Assert(saves == 1 && state.CenKitRemaining == 2 && counter.childItems.Single().Inner.childItems.Count == 2);
    CorpState.Current = new CorpState(SaveSlot.CurrentStore) { Workshop = System.Text.Json.JsonSerializer.Deserialize<WorkshopState>(saved) };
    state = CorpState.Current.Workshop;
    CenStarterKit.Claim("glass", session);
    Assert(state.CenKitRemaining == 2 && counter.childItems.Count == 1);
    session = StoreSession.Capture();
    CenStarterKit.Claim("glass", session);
    CenStarterKit.Claim("glass", session);
    var items = counter.childItems.SelectMany(crate => crate.Inner.childItems).ToArray();
    Assert(state.CenKitRemaining == 0 && items.Count(i => i.identifier == "empty_beer_bottle") == 3);
    Assert(items.Single(i => i.identifier == "energy_credit").GetTagReadonly("power_source_item_energy").GetInt() == 24);
    Assert(Crates.GoodsKey(new CenContact()) == "crate_spacer");
    EmporiumEntry.Instance = null;
});
Check("Shizuka starter resumes from the actually delivered items across a save", () =>
{
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { backInvinvElement = counter };
    var session = StoreSession.Capture();
    var root = CorpState.Current;
    GraphUtils.Capacity = 2;
    ShizukaSupplies.Claim(session);
    Assert(root.Workshop.ShizukaKitRemaining == 5);
    counter.HasCrateSlot = true;
    ShizukaSupplies.Claim(session);
    Assert(counter.childItems.Count == 0);
    root.ShizukaChapter = 1;
    string saved = null;
    counter.AfterAttach = () =>
    {
        void Save() => saved = System.Text.Json.JsonSerializer.Serialize(root.Workshop);
        if (!CompanyTransaction.DeferSave(SaveSlot.CurrentStore, Save)) Save();
    };
    ShizukaSupplies.Claim(session);
    Assert(root.Workshop.ShizukaKitRemaining == 3);
    root = CorpState.Current = new CorpState(SaveSlot.CurrentStore) { ShizukaChapter = 1, Workshop = System.Text.Json.JsonSerializer.Deserialize<WorkshopState>(saved) };
    ShizukaSupplies.Claim(session);
    Assert(root.Workshop.ShizukaKitRemaining == 3 && counter.childItems.Count == 1);
    session = StoreSession.Capture();
    GraphUtils.Capacity = 3;
    ShizukaSupplies.Claim(session);
    ShizukaSupplies.Claim(session);
    var ids = counter.childItems.SelectMany(box => box.Inner.childItems).Select(item => item.identifier);
    Assert(ids.SequenceEqual(new[] { "corp_presence_cartel_reactor", "corp_presence_sleep_moss_block", "corp_presence_sleep_moss_block", "corp_presence_blue_shell_resin", "corp_presence_blue_shell_resin" }));
    Assert(root.Workshop.ShizukaKitRemaining == 0 && Crates.GoodsKey(new ShizukaContact()) == "crate_spacer");
    EmporiumEntry.Instance = null;
});
Check("Shizuka resupply keeps fixed prices and checks blueprint and paid first order independently", () =>
{
    var root = CorpState.Current;
    var stock = ShizukaSupplies.All.ToDictionary(entry => entry.Id, entry => entry.Quote(1.9));
    Assert(stock["@blue_shell_resin"] == 12 && stock["@sleep_moss_block"] == 16 && stock["@sleep_moss_seed"] == 35 && stock["@cartel_reactor"] == 300);
    Assert(stock["@alcohol_preparation_station"] == 300 && stock["@crystal_sleeve"] == 40 && stock["@light_salt_blueprint"] == 35);
    root.ShizukaChapter = 1;
    Assert(ShizukaSupplies.OrderError("@crystal_sleeve", root) != null && ShizukaSupplies.OrderError("@light_salt_blueprint", root) != null);
    Assert(ShizukaSupplies.OrderError("@alcohol_preparation_station", root) != null);
    root.ShizukaChapter = 2;
    Assert(ShizukaSupplies.OrderError("@crystal_sleeve", root) == null && ShizukaSupplies.OrderError("@light_salt_blueprint", root) == null);
    Assert(ShizukaSupplies.OrderError("@alcohol_preparation_station", root) != null);
    root.Workshop.GelOrder = new WorkshopSaleReceipt { Offer = "first_gel", Day = 0, CompletedDay = 0, Amount = 55, Paid = 55, Received = 1 };
    Assert(ShizukaSupplies.OrderError("@alcohol_preparation_station", root) == null);
});
Check("Meridian courier signs only arrived frames and saves the remainder after native placement", () =>
{
    var company = new Company { Id = "meridian" };
    var state = CorpState.Current.Companies[company.Id] = new CompanyState();
    var order = new Order { Kind = MeridianCommissionReceipt.OrderKind, Day = StoreStation.Day,
        Items = Enumerable.Repeat(MeridianFrameDelivery.FrameId, 3).ToList() };
    state.Orders.Add(order);
    Action Book()
    {
        Action sign = null;
        int day = StoreStation.Day;
        Assert(CompanyVisitors.BookDelivery(state.Orders, day, false, () => false, due =>
        {
            sign = CompanyVisitors.Receipt(company, state, due);
            return true;
        }, out _) == true);
        Assert(order.Day == day && order.CourierBookedDay == day);
        Assert(CompanyVisitors.BookDelivery(state.Orders, day, false, () => false, due => throw new Exception("duplicate booking"), out _) == null);
        return sign;
    }
    Assert(CompanyVisitors.BookDelivery(state.Orders, StoreStation.Day - 1, false, () => false,
        due => throw new Exception("early booking"), out _) == null);
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { backInvinvElement = counter };
    Goods.Factory = () => new GameItem { identifier = MeridianFrameDelivery.FrameId };
    GraphUtils.Capacity = 2;
    Book()();
    Assert(order.Items.Count == 3 && counter.childItems.Count == 0 && order.Day == StoreStation.Day + 1);
    StoreStation.Day++;
    counter.HasCrateSlot = true;
    int saved = -1;
    counter.AfterAttach = () =>
    {
        Assert(CompanyTransaction.DeferSave(SaveSlot.CurrentStore, () => saved = state.Orders.Sum(o => o.Items.Count)));
        throw new Exception("redraw after placement");
    };
    var sign = Book();
    sign(); sign();
    Assert(saved == 1 && order.Items.Count == 1 && counter.childItems.Single().Inner.childItems.Count == 2);
    StoreStation.Day++;
    Book()();
    Assert(saved == 0 && state.Orders.Count == 0 && counter.childItems.SelectMany(crate => crate.Inner.childItems).Count() == 3);
    EmporiumEntry.Instance = null;
});
Check("Meridian spent contacts reach saved back inventory; concurrent ordinary goods still reach the front", () =>
{
    var company = new Company { Id = "meridian", Catalog = new() { new CatalogEntry { Id = Order.SpentContacts } } };
    var state = CorpState.Current.Companies[company.Id] = new CompanyState();
    var contacts = new Order { Day = StoreStation.Day, Items = new() { Order.SpentContacts, Order.SpentContacts } };
    var regular = new Order { Day = StoreStation.Day, Items = new() { "ordinary_part" } };
    state.Orders.Add(contacts); state.Orders.Add(regular);
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { backInvinvElement = counter, frontInvinvElement = new GameGridInventory() };
    PlayerStore.Placed.Clear();
    GraphUtils.Capacity = 10;
    Action Book()
    {
        Action receipt = null;
        Assert(CompanyVisitors.BookDelivery(state.Orders, StoreStation.Day, false, () => false, due =>
        {
            receipt = CompanyVisitors.Receipt(company, state, due);
            return true;
        }, out _) == true);
        return receipt;
    }
    Book()();
    Assert(contacts.Kind == Order.SpentContacts && contacts.Items.Count == 2 && counter.childItems.Count == 0);
    Assert(!state.Orders.Contains(regular) && PlayerStore.Placed.Count == 1);
    Assert(contacts.Day == StoreStation.Day + 1);
    StoreStation.Day++;
    counter.HasCrateSlot = true;
    string saved = null;
    counter.AfterAttach = () =>
    {
        void Save() => saved = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string,string[]>
        {
            ["backInvJSON"] = counter.childItems.SelectMany(box => box.Inner.childItems).Select(i => i.identifier).ToArray(),
            ["meridianOrders"] = state.Orders.SelectMany(o => o.Items).ToArray()
        });
        Assert(CompanyTransaction.DeferSave(SaveSlot.CurrentStore, Save));
    };
    var sign = Book();
    sign(); sign();
    var restored = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string[]>>(saved);
    Assert(restored["backInvJSON"].SequenceEqual(new[] { "corp_presence_rosen_spent_contact", "corp_presence_rosen_spent_contact" }));
    Assert(restored["meridianOrders"].Length == 0 && state.Orders.Count == 0 && PlayerStore.Placed.Count == 1);
    EmporiumEntry.Instance = null;
});
Check("Cen courier settles once on the save-backed counter even when the front counter is full", () =>
{
    Crates.Reset();
    GraphUtils.Capacity = 10;
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { backInvinvElement = counter, frontInvinvElement = new GameGridInventory { HasSpace = false } };
    var company = new CenContact { Id = "lower_mutual", Catalog = CenSupplies.All.ToList() };
    var state = new CompanyState();
    var order = new Order { Items = new() { "empty_beer_bottle", CenSupplies.BatteryOrder } };
    CorpState.Current.Companies[company.Id] = state;
    state.Orders.Add(order);
    CompanyVisitors.Receipt(company, state, new() { order })();
    Assert(order.Items.Count == 2 && counter.childItems.Count == 0);
    counter.HasCrateSlot = true;
    Goods.Factory = () => new GameItem { identifier = "empty_beer_bottle" };
    int savedOrders = -1, savedPieces = -1;
    counter.AfterAttach = () =>
    {
        void Save() { savedOrders = state.Orders.Count; savedPieces = counter.childItems.Single().Inner.childItems.Count; }
        if (!CompanyTransaction.DeferSave(SaveSlot.CurrentStore, Save)) Save();
    };
    var receipt = CompanyVisitors.Receipt(company, state, new() { order });
    receipt();
    receipt();
    Assert(savedOrders == 0 && savedPieces == 2 && state.Orders.Count == 0 && counter.childItems.Count == 1);
    Assert(counter.childItems[0].Inner.childItems.Single(item => item.identifier == "energy_credit").GetTagReadonly("power_source_item_energy").GetInt() == 24);
    EmporiumEntry.Instance = null;
});
Check("escapee ignores the unsaved front counter", () =>
{
    var store = new EmporiumEntry { invElement = new GameInventory(), backInvinvElement = new GameGridInventory(), frontInvinvElement = new GameGridInventory() };
    var creature = new GameItemElement();
    Assert(EscapeePlacement.TryPlace(store, creature) && store.invElement.childItems.Contains(creature));
    while (GraphUtils.CanAccept(store.invElement, null)) store.invElement.childItems.Add(new GameItem());
    creature = new GameItemElement();
    Assert(EscapeePlacement.TryPlace(store, creature) && store.backInvinvElement.childItems.Contains(creature));
    while (GraphUtils.CanAccept(store.backInvinvElement, null)) store.backInvinvElement.childItems.Add(new GameItem());
    var pending = new GameItemElement();
    Assert(!EscapeePlacement.TryPlace(store, pending) && pending.parentInventory == null && store.frontInvinvElement.childItems.Count == 0);
});
Check("panel catalog resolves language live and retries a failed name", () =>
{
    var panel = new CorpPresence.UI.PanelCatalogState();
    Goods.Factory = () => null;
    Assert(panel.Name("sample") == "sample");
    var sample = new GameItem(); Goods.Factory = () => sample;
    L.En = false; Assert(panel.Name("sample") == "中文");
    L.En = true; Assert(panel.Name("sample") == "English");
    panel.Reset(); panel.Reset(); Assert(sample.DestroyCount == 1);
    L.En = false;
});
Check("catalog factory owns creation independently of display page", () =>
{
    int calls = 0;
    var entry = new CatalogEntry { Id = "sample", Page = "display", Factory = id => { calls++; return new GameItem { identifier = id, Value = 77 }; } };
    Assert(entry.BaseValue() == 77);
    entry.Page = "renamed";
    Assert(entry.BaseValue() == 77);
    var delivered = entry.Make();
    Assert(delivered.identifier == "sample" && delivered.Value == 77 && calls == 3);
    CatalogPricing.Release(entry);
    delivered.Destroy();
});
Check("explicit null catalog factory never falls through to default goods", () =>
{
    int made = 0; Goods.Factory = () => { made++; return new GameItem(); };
    var entry = new CatalogEntry { Id = "sample", Factory = _ => null };
    Assert(entry.Make() == null && entry.BaseValue() == -1 && made == 0);
});
CatalogEntry Entry() => new CatalogEntry { Id="sample", Page="test" };
Check("bundle overflow fails closed", () => { Goods.Factory=()=>new GameItem{Value=int.MaxValue}; Assert(new CatalogEntry{Id="sample",Bundle=2}.BaseValue()==-1); });
Check("nonfinite rate fails closed", () => Assert(Entry().Quote(double.PositiveInfinity)==0));
Check("catalog and order prices include contraband markups and optional events", () =>
{
    var sample = new GameItem { Value = 100, EventPercent = 20, IsContraband = true };
    Goods.Factory = () => sample;
    var entry = Entry();
    int OrderQuote() => entry.Quote(1.2);
    foreach (var (level, list, order) in new[] { ("LOW", 155, 186), ("MID", 190, 228), ("HIGH", 220, 264), ("CRITICAL", 270, 324) })
    {
        sample.Level = "CONTRABAND_LEVEL_" + level;
        Assert(entry.ListValue() == list && OrderQuote() == order);
        Assert(entry.BaseValue() == 100);
    }
    sample.Level = "CONTRABAND_LEVEL_LOW";
    SaveSlot.CurrentStore.contrabandMarkupLow = 50;
    Assert(OrderQuote() == 204);
    Settings.OrderEvents = false;
    try { Assert(OrderQuote() == 180); }
    finally { Settings.OrderEvents = true; }
    sample.IsContraband = false;
    Assert(OrderQuote() == 144);
});

Check("restricted classes add their markups and luxury alone only uses event pricing", () =>
{
    var sample = new GameItem { Value = 100, EventPercent = 20 };
    Goods.Factory = () => sample;
    var entry = Entry();
    foreach (var (type, expected) in new[] { ("RESTRICTED_1", 137), ("RESTRICTED_2", 155), ("RESTRICTED_3", 170), ("LUXURY_ITEM", 120) })
    {
        sample.RestrictedType = type;
        Assert(entry.ListValue() == expected && entry.Quote(1) == expected && entry.BaseValue() == 100);
    }
});

Check("a permit granted the same day refreshes the quoted classification", () =>
{
    var store = SaveSlot.CurrentStore;
    var unlicensed = new GameItem { Value = 100, IsContraband = true, Level = "CONTRABAND_LEVEL_MID" };
    var licensed = new GameItem { Value = 100, RestrictedType = "RESTRICTED_2" };
    Goods.Factory = () => store.ActivePermits.Count == 0 ? unlicensed : licensed;
    var entry = Entry();
    Assert(entry.Quote(1) == 170);
    store.ActivePermits.Add(("FIREARM", 2));
    Assert(entry.Quote(1) == 135 && unlicensed.DestroyCount == 1);
});

Check("day change releases old sample", () => { var sample=new GameItem(); Goods.Factory=()=>sample; var e=Entry(); e.BaseValue(); StoreStation.Day++; Goods.Factory=()=>new GameItem(); e.BaseValue(); Assert(sample.DestroyCount==1); });
Check("inventory sample is never destroyed or quoted", () => { var sample=new GameItem{parentInventory=new GameInventory()}; Goods.Factory=()=>sample; var e=Entry(); Assert(e.BaseValue()==-1); Assert(sample.DestroyCount==0); });
Check("same-store modData replacement invalidates sample", () => {var sample=new GameItem(); Goods.Factory=()=>sample; var e=Entry(); e.BaseValue(); SaveSlot.CurrentStore.modData=new(); Goods.Factory=()=>new GameItem(); e.BaseValue(); Assert(sample.DestroyCount==1);});
Check("value callback changing generation fails closed", () => { Goods.Factory=()=>new GameItem{Read=()=>{GameResources.Generation++;return 10;}}; Assert(Entry().BaseValue()==-1); });
Check("session invalidated by raw binding replacement", () => {var s=StoreSession.Capture(); Assert(s.IsCurrent); SaveSlot.CurrentStore.modData["CorpPresence"]="new"; Assert(!s.IsCurrent);});
Check("reset releases sample once", () => { var sample=new GameItem(); Goods.Factory=()=>sample; Entry().BaseValue(); CatalogPricing.Reset(); CatalogPricing.Reset(); Assert(sample.DestroyCount==1); });
Check("language is resolved from current sample", () => { var e=Entry(); L.En=false; Assert(e.Name()=="中文"); L.En=true; Assert(e.Name()=="English"); });
Check("empty crate burst drains in FIFO slices, pauses during dragging and ignores refilled crates", () =>
{
    Crates.Reset();
    const int count = 1024;
    var boxes = Enumerable.Range(0, count).Select(i => Crates.CreateShell()).ToArray();
    var order = new List<int>();
    for (int i = 0; i < count; i++)
    {
        int number = i;
        boxes[i].OnDestroy = () => order.Add(number);
    }
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    foreach (var box in boxes)
    {
        var inv = Crates.InnerOf(box);
        inv.onSlotRemoveItemEndFunc(null, inv, null);
        inv.onSlotRemoveItemEndFunc(null, inv, null);
    }
    long queuedBytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    var keep = Crates.InnerOf(boxes[count - 1]);
    keep.childItems.Add(new GameItem());
    try
    {
        ItemMouseDragHandler.current = new ItemMouseDragHandler { IsDraggingItem = true };
        Crates.Tick();
        Assert(order.Count == 0);
        ItemMouseDragHandler.current.IsDraggingItem = false;
        Crates.Tick();
        int first = order.Count, peak = first, ticks = 1;
        while (order.Count < count - 1 && ticks < count)
        {
            int before = order.Count;
            Crates.Tick();
            peak = Math.Max(peak, order.Count - before);
            ticks++;
        }
        Console.WriteLine($"crate burst: first={first}, peak={peak}, ticks={ticks}, destroyed={order.Count}, enqueueBytes={queuedBytes}");
        Assert(order.SequenceEqual(Enumerable.Range(0, count - 1)));
        Assert(first > 0 && peak <= 8 && boxes[count - 1].DestroyCount == 0);
        keep.childItems.Clear();
        keep.onSlotRemoveItemEndFunc(null, keep, null);
        Crates.Tick();
        Assert(order.Count == count && order[count - 1] == count - 1);
    }
    finally { ItemMouseDragHandler.current = null; Crates.Reset(); }
});
Check("crate reset cancels old queued cleanup", () => { Crates.Reset(); var crate=Crates.CreateShell(); var inv=Crates.InnerOf(crate); inv.onSlotRemoveItemEndFunc(null, inv, null); Crates.Reset(); Crates.Tick(); Assert(crate.DestroyCount==0); });
Check("crate cleanup reentry and reset preserve next crate", () => { Crates.Reset(); var a=Crates.CreateShell(); var b=Crates.CreateShell(); var ai=Crates.InnerOf(a); var bi=Crates.InnerOf(b); ai.onSlotRemoveItemEndFunc(null,ai,null); bi.onSlotRemoveItemEndFunc(null,bi,null); a.OnDestroy=()=>{Crates.Tick();Crates.Reset();}; Crates.Tick(); Assert(a.DestroyCount==1&&b.DestroyCount==0); });
Check("crate callback cannot cross dictionary replacement", () => {Crates.Reset();var crate=Crates.CreateShell();var inv=Crates.InnerOf(crate);SaveSlot.CurrentStore.modData=new();inv.onSlotRemoveItemEndFunc(null,inv,null);Crates.Tick();Assert(crate.DestroyCount==0);});
Check("delivery merges orders into maximum three crates", () => { Crates.Reset(); PlayerStore.Placed.Clear(); GraphUtils.Capacity=2; Goods.Factory=()=>new GameItem(); var c=new Company();var s=new CompanyState();var orders=Enumerable.Range(0,4).Select(i=>new Order{Items=new List<string>{"a","b"}}).ToList();s.Orders.AddRange(orders);CorpState.Current.Companies[c.Id]=s;CompanyVisitors.Receipt(c,s,orders)();Assert(PlayerStore.Placed.Count==3);Assert(orders.Sum(o=>o.Items.Count)==2);Assert(s.Orders.Count==1); });
Check("Jackson paid overdue equipment reaches a real registered crate",()=>{Crates.Reset();PlayerStore.Placed.Clear();GraphUtils.Capacity=10;var c=new Company{Id="jackson_private",Catalog=new(){new CatalogEntry{Id="@rat_wheel_generator"},new CatalogEntry{Id="animal_cage"},new CatalogEntry{Id="livestock_feed_dispenser"}}};var s=new CompanyState();var o=new Order{Day=0,Items=new(){"@rat_wheel_generator","animal_cage","livestock_feed_dispenser"}};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;CompanyVisitors.Receipt(c,s,new(){o})();Assert(PlayerStore.Placed.Count==1&&o.Items.Count==0&&s.Orders.Count==0&&PlayerStore.Placed[0].Inner.childItems.Count==3);});
Check("every equipment supplier maps to a registered crate",()=>{foreach(var id in new[]{"pastel","davre","solana","spacer","meridian","carmicheal","jackson_private"})Assert(Goods.RegisteredCrates.Contains(Crates.GoodsKey(new Company{Id=id})));Assert(Goods.RegisteredCrates.Contains(Crates.GoodsKey(new CorpPresence.Malice.RebelCo())));});
Check("missing Jackson crate preserves the paid order for retry",()=>{Crates.Reset();PlayerStore.Placed.Clear();GraphUtils.Capacity=10;var c=new Company{Id="jackson_private"};var s=new CompanyState();var o=new Order{Day=0,Items=new(){"@rat_wheel_generator"}};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;var key=Crates.GoodsKey(c);Assert(Goods.RegisteredCrates.Remove(key));try{CompanyVisitors.Receipt(c,s,new(){o})();Assert(PlayerStore.Placed.Count==0&&o.Items.Count==1&&s.Orders.Count==1);}finally{Goods.RegisteredCrates.Add(key);}StoreStation.Day++;CompanyVisitors.Receipt(c,s,new(){o})();Assert(PlayerStore.Placed.Count==1&&o.Items.Count==0&&s.Orders.Count==0);});
Check("receipt for replaced dictionary leaves all orders", () => {var c=new Company();var s=new CompanyState();var o=new Order{Items=new List<string>{"a"}};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;var receipt=CompanyVisitors.Receipt(c,s,new(){o});SaveSlot.CurrentStore.modData=new();receipt();Assert(o.Items.Count==1&&o.Day==0);});
Check("fragmented counter defers before creating goods and retries when a crate fits", () =>
{
    Crates.Reset();
    PlayerStore.Placed.Clear();
    GraphUtils.Capacity = 10;
    var counter = new GameGridInventory { HasCrateSlot = false };
    EmporiumEntry.Instance = new EmporiumEntry { frontInvinvElement = counter };
    try
    {
        int made = 0;
        Goods.Factory = () => { made++; return new GameItem(); };
        var company = new Company();
        var state = new CompanyState();
        var order = new Order { Day = StoreStation.Day, Items = new() { "a", "b" } };
        state.Orders.Add(order);
        CorpState.Current.Companies[company.Id] = state;
        CompanyVisitors.Receipt(company, state, new() { order })();
        Assert(made == 0 && PlayerStore.Placed.Count == 0);
        Assert(order.Day == StoreStation.Day + 1 && order.Items.SequenceEqual(new[] { "a", "b" }) && state.Orders.Contains(order));
        StoreStation.Day++;
        counter.HasCrateSlot = true;
        CompanyVisitors.Receipt(company, state, new() { order })();
        Assert(made == 2 && PlayerStore.Placed.Count == 1 && state.Orders.Count == 0);
    }
    finally { EmporiumEntry.Instance = null; }
});
Check("a successful slot probe does not commit an order when placement fails", () =>
{
    Crates.Reset();
    PlayerStore.Placed.Clear();
    GraphUtils.Capacity = 10;
    EmporiumEntry.Instance = new EmporiumEntry { frontInvinvElement = new GameGridInventory() };
    try
    {
        var store = SaveSlot.CurrentStore;
        store.RefusePlacement = true;
        var company = new Company();
        var state = new CompanyState();
        var order = new Order { Day = StoreStation.Day, Items = new() { "a" } };
        state.Orders.Add(order);
        CorpState.Current.Companies[company.Id] = state;
        CompanyVisitors.Receipt(company, state, new() { order })();
        Assert(PlayerStore.Placed.Count == 0 && order.Day == StoreStation.Day + 1);
        Assert(order.Items.SequenceEqual(new[] { "a" }) && state.Orders.Contains(order));
    }
    finally { EmporiumEntry.Instance = null; }
});
Check("nightly replacement during payment stops later writes", () => {var c=new Company();var s=new CompanyState{TrafficOn=true,VipOn=true,DealerJoined=true,WeekSales=100,DealerSinceDay=-5};CorpState.Current.Companies[c.Id]=s;Companies.All=new(){c};Services.PayHook=()=>{SaveSlot.CurrentStore.modData=new();return null;};Services.OnNightlyServices();Assert(s.Visitors.Count==0&&s.VipOn&&s.WeekSales==100&&s.Orders.Count==0);});
Check("nightly raw value change during payment stops later writes", () => {var c=new Company();var s=new CompanyState{TrafficOn=true,VipOn=true};CorpState.Current.Companies[c.Id]=s;Companies.All=new(){c};Services.PayHook=()=>{SaveSlot.CurrentStore.modData["CorpPresence"]="new";return "error";};Services.OnNightlyServices();Assert(s.TrafficOn&&s.VipOn&&s.Visitors.Count==0);});
Check("delivery refuses borrowed inventory factory result", () => {var sample=new GameItem{parentInventory=new GameInventory()};var owner=sample.parentInventory;Goods.Factory=()=>sample;var c=new Company();var s=new CompanyState();var o=new Order{Items=new(){"a"}};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;CompanyVisitors.Receipt(c,s,new(){o})();Assert(sample.parentInventory==owner&&sample.DestroyCount==0&&o.Items.Count==1);});
Check("native loaded crate rebinds after state and cleanup reset", () => {Crates.Reset();var loaded=Crates.CreateShell();loaded.identifier="crate_company";loaded.parentInventory=new GameInventory();var inv=Crates.InnerOf(loaded);CorpState.Current=null;Crates.Reset();CorpState.Current=new CorpState(SaveSlot.CurrentStore);EmporiumEntry.Instance=new EmporiumEntry{OwnedItems=new(){loaded}};typeof(Crates).GetMethod("RebindLoaded")?.Invoke(null,null);inv.onSlotRemoveItemEndFunc(null,inv,null);Crates.Tick();Assert(loaded.DestroyCount==1);});
Check("postload rebind excludes retained old world crate", () => {Crates.Reset();var stale=Crates.CreateShell();stale.identifier="crate_company";stale.parentInventory=new GameInventory();var oldInventory=Crates.InnerOf(stale);SaveSlot.CurrentStore=new PlayerStore();CorpState.Current=new CorpState(SaveSlot.CurrentStore);Crates.Reset();var current=Crates.CreateShell();current.identifier="crate_company";current.parentInventory=new GameInventory();EmporiumEntry.Instance=new EmporiumEntry{OwnedItems=new(){current}};typeof(Crates).GetMethod("RebindLoaded")?.Invoke(null,null);oldInventory.onSlotRemoveItemEndFunc(null,oldInventory,null);Crates.Tick();Assert(stale.DestroyCount==0);var inv=Crates.InnerOf(current);inv.onSlotRemoveItemEndFunc(null,inv,null);Crates.Tick();Assert(current.DestroyCount==1);});
Check("unready native shell binds once after resources complete", () => {Crates.Reset();GameResources.Ready=false;var loaded=Crates.CreateShell();loaded.identifier="crate_company";loaded.parentInventory=new GameInventory();var inv=Crates.InnerOf(loaded);CorpState.Current=null;Crates.Reset();GameResources.Ready=true;CorpState.Current=new CorpState(SaveSlot.CurrentStore);EmporiumEntry.Instance=new EmporiumEntry{OwnedItems=new(){loaded}};Crates.RebindLoaded();Crates.RebindLoaded();Assert(inv.onSlotRemoveItemEndFunc.GetInvocationList().Length==1);inv.onSlotRemoveItemEndFunc(null,inv,null);Crates.Tick();Assert(loaded.DestroyCount==1);});
Check("stack mod cap five delivers two stacks and clears ten order entries",()=>{Crates.Reset();PlayerStore.Placed.Clear();GraphUtils.Capacity=120;GraphUtils.Stacking=true;var c=new Company();var s=new CompanyState();var o=new Order{Items=Enumerable.Repeat("a",10).ToList()};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;CompanyVisitors.Receipt(c,s,new(){o})();Assert(PlayerStore.Placed.Count==1);var items=PlayerStore.Placed[0].Inner.childItems;Assert(items.Count==2&&items.All(x=>x.unitCount==5));Assert(o.Items.Count==0&&s.Orders.Count==0);});
Check("confirmed crate merge releases only the exhausted detached source", () =>
{
    Crates.Reset();
    GraphUtils.Capacity = 120;
    GraphUtils.Stacking = true;
    var box = Crates.CreateShell();
    var target = new GameItemElement();
    var source = new GameItemElement();
    Assert(Crates.Put(box, target));
    source.OnDestroy = () => throw new Exception("after destruction");
    Assert(Crates.Put(box, source));
    Assert(source.unitCount == 0 && source.DestroyCount == 1 && target.DestroyCount == 0);
    Assert(ReferenceEquals(box.Inner.childItems.Single(), target) && target.unitCount == 2);
});
Check("loaded crate preserves native slot policy and existing stack",()=>{Crates.Reset();var box=Crates.CreateShell();box.identifier="crate_company";box.parentInventory=new GameInventory();var inv=box.Inner;Func<GameItem,GameInventory,SlotMarker,int> policy=(_,_,_)=>9;inv.maxSlotAmountItemFunc=policy;inv.childItems.Add(new GameItem{unitCount=5,parentInventory=inv});EmporiumEntry.Instance=new EmporiumEntry{OwnedItems=new(){box}};Crates.RebindLoaded();Assert(ReferenceEquals(inv.maxSlotAmountItemFunc,policy)&&inv.childItems.Single().unitCount==5);});
Check("refused crate transfer preserves source quantity",()=>{Crates.Reset();GraphUtils.Capacity=0;var box=Crates.CreateShell();var source=new GameItem();Assert(!Crates.Put(box,source)&&source.unitCount==1&&box.Inner.childItems.Count==0);});
Check("without stacking delivery retains ten individual items",()=>{Crates.Reset();PlayerStore.Placed.Clear();GraphUtils.Capacity=120;var c=new Company();var s=new CompanyState();var o=new Order{Items=Enumerable.Repeat("a",10).ToList()};s.Orders.Add(o);CorpState.Current.Companies[c.Id]=s;CompanyVisitors.Receipt(c,s,new(){o})();Assert(PlayerStore.Placed.Count==1&&PlayerStore.Placed[0].Inner.childItems.Count==10&&o.Items.Count==0);});
Check("different identifiers retain independent quantities",()=>{Crates.Reset();GraphUtils.Capacity=120;GraphUtils.Stacking=true;var box=Crates.CreateShell();foreach(var id in new[]{"a","a","b","b","b"})Assert(Crates.Put(box,new GameItem{identifier=id}));Assert(box.Inner.childItems.Count==2&&box.Inner.childItems.Single(x=>x.identifier=="a").unitCount==2&&box.Inner.childItems.Single(x=>x.identifier=="b").unitCount==3);});
Check("stacking preserves crate native default capacity policy",()=>{Crates.Reset();var box=Crates.CreateShell();Assert(box.Inner.maxSlotAmountItemFunc==null);});
Check("placed crate retains a live controller after clearing its order", () =>
{
    Crates.Reset(); PlayerStore.Placed.Clear(); GraphUtils.Capacity = 10;
    Goods.Factory = () => new GameItem { identifier = "corp_presence_cargo_sort_controller" };
    var company = new Company { Id = "jackson_private", Catalog = new() { new CatalogEntry { Id = "@cargo_sort_controller" } } };
    var state = new CompanyState();
    var order = new Order { Items = new() { "@cargo_sort_controller" } };
    state.Orders.Add(order); CorpState.Current.Companies[company.Id] = state;
    CompanyVisitors.Receipt(company, state, new() { order })();
    Assert(PlayerStore.Placed.Count == 1 && state.Orders.Count == 0 && order.Items.Count == 0);
    var crate = PlayerStore.Placed.Single();
    var inventory = Crates.InnerOf(crate);
    var controller = inventory.childItems.Single();
    Assert(crate.parentInventory != null && controller.parentInventory == inventory && controller.unitCount == 1
        && controller.identifier == "corp_presence_cargo_sort_controller" && controller.DestroyCount == 0);
});
void WithReload(Action exercise)
{
    ItemRegistry.Install();
    try
    {
        var original = new ModItemDirectory();
        Assert(DirectoryMaster.AddDirectory(original));
        var store = SaveSlot.CurrentStore;
        var state = CorpState.Current;
        SaveSlot.CurrentStore = null;
        CorpState.Current = null;
        StoreSession.Invalidate();
        original.SceneObjectDestroyed = true;
        Assert(original == null && !DirectoryMaster.AddDirectory(new ModItemDirectory()));
        SaveSlot.CurrentStore = store;
        CorpState.Current = state;
        exercise();
    }
    finally { ItemRegistry.Uninstall(); DirectoryMaster.Current = null; }
}

Check("paid order after menu reload delivers physical goods exactly once", () =>
{
    var company = new Company();
    var state = new CompanyState();
    var order = new Order { Items = new() { "corp_presence_paid_goods", "corp_presence_paid_goods" } };
    state.Orders.Add(order);
    CorpState.Current.Companies[company.Id] = state;
    WithReload(() =>
    {
        Crates.Reset();
        PlayerStore.Placed.Clear();
        GraphUtils.Capacity = 10;
        var receive = CompanyVisitors.Receipt(company, state, new() { order });
        StoreSession.RecordInventoryLoad("partial", true);
        receive();
        Assert(PlayerStore.Placed.Count == 0 && state.Orders.Contains(order) && order.Items.Count == 2);
        StoreSession.Invalidate();
        receive();
        Assert(PlayerStore.Placed.Count == 0 && order.Items.Count == 2);
        receive = CompanyVisitors.Receipt(company, state, new() { order });
        receive();
        receive();
        CompanyVisitors.Receipt(company, state, new() { order })();
        var crate = PlayerStore.Placed.Single();
        Assert(crate.identifier == "corp_presence_crate_pastel" && crate.parentInventory != null);
        Assert(Crates.InnerOf(crate).childItems.Count == 2 &&
            Crates.InnerOf(crate).childItems.All(item => item.identifier == "corp_presence_paid_goods" && item.DestroyCount == 0));
        Assert(state.Orders.Count == 0 && order.Items.Count == 0);
    });
});

Check("first visit after menu reload places a card and unlocks its contact once", () => WithReload(() =>
{
    PlayerStore.Placed.Clear();
    Phone.Activations = Notebook.Refreshes = 0;
    var company = new Company { CharacterId = "milo-reload-check" };
    var state = new CompanyState { Coop = 20 };
    Companies.All.Add(company);
    CorpState.Current.Companies[company.Id] = state;
    try
    {
        StoreSession.RecordInventoryLoad("partial", true);
        Services.MaybeGiveCard(company.CharacterId);
        Assert(PlayerStore.Placed.Count == 0 && !state.CardGiven && Phone.Activations == 0);
        StoreSession.Invalidate();
        Services.MaybeGiveCard(company.CharacterId);
        Services.MaybeGiveCard(company.CharacterId);
        var card = PlayerStore.Placed.Single();
        Assert(card.identifier == "corp_presence_card_pastel" && card.parentInventory != null);
        Assert(state.CardGiven && Phone.Activations == 1 && Notebook.Refreshes == 1);
    }
    finally { Companies.All.Remove(company); }
}));

Check("grinder after menu reload places mince and paste and commits input calories", () => WithReload(() =>
{
    GraphUtils.Capacity = 10;
    var machine = new GameItem();
    var output = new GameInventory();
    foreach (var (id, calories, result, portions) in new[]
    {
        ("raw_meat", 1200, "corp_presence_fine_mince", 4),
        ("fish_fillet", 400, "corp_presence_fish_mince", 2),
        ("nutrifruit", 300, "corp_presence_fruit_paste", 1)
    })
    {
        var input = new GameInventory();
        var food = new GameItem { identifier = id };
        food.ModifyTag("CALORIE_VALUE_TAG", tag => tag.SetInt(calories));
        GraphUtils.TryAcceptAll(input, food);
        Canning.Process(machine, input, output);
        Assert(input.childItems.Count == 0 && food.DestroyCount == 1);
        Assert(output.childItems.Count(item => item.identifier == result && item.parentInventory == output) == portions);
    }
    Assert(Canning.FruitReserve(machine) == 60);
}));

Check("menu transition invalidates old callbacks even if original save references return", () =>
{
    PlayerStore.Placed.Clear();
    var company = new Company();
    var state = new CompanyState();
    var order = new Order { Items = new() { "a" } };
    state.Orders.Add(order);
    CorpState.Current.Companies[company.Id] = state;
    var oldReceipt = CompanyVisitors.Receipt(company, state, new() { order });
    var session = StoreSession.Capture();
    Assert(session.IsCurrent);
    WithReload(() =>
    {
        oldReceipt();
        Assert(PlayerStore.Placed.Count == 0 && order.Items.Count == 1 && state.Orders.Contains(order));
    });
    Assert(!session.IsCurrent && StoreSession.Capture().IsCurrent);
});

Check("receipt from save A cannot place goods or settle orders in save B", () =>
{
    PlayerStore.Placed.Clear();
    var company = new Company();
    var original = new CompanyState();
    var order = new Order { Items = new() { "a" }, Cash = 20 };
    original.Orders.Add(order);
    CorpState.Current.Companies[company.Id] = original;
    var receipt = CompanyVisitors.Receipt(company, original, new() { order });
    WithReload(() =>
    {
        SaveSlot.CurrentStore = new PlayerStore { runID = "B" };
        CorpState.Current = new CorpState(SaveSlot.CurrentStore) { RunId = "B" };
        var current = new CompanyState();
        CorpState.Current.Companies[company.Id] = current;
        receipt();
        Assert(PlayerStore.Placed.Count == 0 && current.Orders.Count == 0);
        Assert(original.Orders.Contains(order) && order.Items.Count == 1 && order.Cash == 20);
    });
});

Check("grinder keeps a full batch on factory failure and credits a small fish to its own reserve", () => WithReload(() =>
{
    GraphUtils.Capacity = 10;
    var machine = new GameItem();
    var input = new GameInventory();
    var output = new GameInventory();
    var fish = new GameItem { identifier = "small_fish_fillet" };
    fish.ModifyTag("CALORIE_VALUE_TAG", tag => tag.SetInt(120));
    GraphUtils.TryAcceptAll(input, fish);
    MaintenanceDiagnostics.Faults.Clear();
    Canning.Process(machine, input, output);
    Assert(fish.DestroyCount == 1 && Canning.FruitReserve(machine) == 0 && output.childItems.Count == 0);
    Assert(machine.GetTagReadonly("CORP_GRIND_FISH_KCAL_INT").GetInt() == 120);
    Assert(!MaintenanceDiagnostics.Faults.Any());
    var fruit = new GameItem { identifier = "nutrifruit" };
    fruit.ModifyTag("CALORIE_VALUE_TAG", tag => tag.SetInt(300));
    GraphUtils.TryAcceptAll(input, fruit);
    DirectoryMaster.Current.factoryDictionary.Remove("corp_presence_fruit_paste");
    Canning.Process(machine, input, output);
    Assert(fruit.DestroyCount == 0 && input.childItems.Contains(fruit));
    Assert(Canning.FruitReserve(machine) == 0 && output.childItems.Count == 0);
}));

Check("diagnostics distinguish a missing local factory and identify its item", () => WithReload(() =>
{
    const string id = "corp_presence_fruit_paste";
    MaintenanceDiagnostics.Faults.Clear();
    DirectoryMaster.Current.factoryDictionary.Remove(id);
    Assert(ItemRegistry.Create(id) == null);
    Assert(MaintenanceDiagnostics.Faults.Any(fault => fault.Stage == "resolve" && fault.Code == "local_entry_missing" && fault.ItemId == id));
    var counters = new List<MaintenanceCounter>();
    ItemRegistry.AppendDiagnostics(counters);
    Assert(counters.Single(counter => counter.Name == "items.registered").Value == ItemIdentity.All.Count);
    Assert(counters.Single(counter => counter.Name == "items.resolvable").Value == ItemIdentity.All.Count - 1);
}));

Console.WriteLine($"{passed} passed, {failed} failed"); return failed==0?0:1;
namespace CorpPresence {
class PlayerStore {public List<(string,int)> ActivePermits=new(); public int contrabandMarkupLow=35, contrabandMarkupMid=70, contrabandMarkupHigh=100, contrabandMarkupCritial=150;public string runID="run"; public Dictionary<string,string> modData=new();public static PlayerStore Instance=>SaveSlot.CurrentStore;public void AddNightLog(string text,string color=null){}public Client currentClientInstance; public static List<GameItem> Placed=new();public bool RefusePlacement; public bool TryAddDirectSellingItemToTable(GameItem crate,bool isOwend){if(RefusePlacement)return false;Placed.Add(crate);crate.parentInventory=new GameInventory();return true;}}
static class SaveSlot {public static PlayerStore CurrentStore;public static bool CanWrite(string key)=>true;}
static class GameResources {public static bool Ready=true;public static long Generation;}
class CorpState {public int ShizukaChapter;public WorkshopState Workshop=new();public static CorpState Current;public string RunId="run";public Dictionary<string,CompanyState> Companies=new();SaveBinding binding; public CorpState(PlayerStore s){binding=new SaveBinding(s,"CorpPresence");} public bool IsBoundTo(PlayerStore s)=>binding.Matches(s);public static CorpState Get()=>Current;}

class GameItem:GraphNodeStorage {
    public System.Func<GameItem, GameItem, bool> mayStackItemFunc { get; set; }
public long unitValue;
    public bool IsContraband; public string Level; public string RestrictedType; public bool IsGameItemType(string type)=>type==RestrictedType; public int EventPercent; private readonly Dictionary<string,TagState> tags=new(); public bool IsTag(string tag)=>tags.ContainsKey(tag) || tag=="CONTRABAND_ITEM_TAG" && IsContraband; public TagState GetTagReadonly(string tag)=>tags.GetValueOrDefault(tag) ?? new TagState{Value=Level}; public void ModifyTag(string tag,Action<TagState> change){if(!tags.TryGetValue(tag,out var state))tags[tag]=state=new TagState();change(state);} public string spritePath; public void SetUnitCount(int count)=>unitCount=count;public GameInventory parentInventory;public GameInventory Inner;public string identifier="item"; public int unitCount=1; public long Value=10;public int DestroyCount;public Func<long> Read;public Action OnDestroy; public long GetCurrentValue(bool useRetailMarkup,bool withChild,bool includeEvents,bool forceMarkup,long extraMarketMod)=>Read?.Invoke()??(long)Math.Round(Value*(1+((includeEvents?EventPercent:0)+extraMarketMod)/100.0));public void Destroy(){DestroyCount++;parentInventory?.childItems.Remove(this);parentInventory=null;OnDestroy?.Invoke();}public string GetDisplayName()=>L.En?"English":"中文";public GameItem SetContentWindow(PixelWindow window){Inner=window.Inventory;return this;}public void EnableTag(string tag){}}
static partial class Goods {public static Func<GameItem> Factory;public static GameItem Build(ItemIdentity.Entry entry){var item=entry.Goods.StartsWith("crate_")?Crates.CreateShell():new GameItem();item.identifier=entry.Id;return item;}public static bool Has(string id)=>false;public static GameItem MakeSpecial(string id){var item=DirectoryMaster.Current is null ? Factory() : null;if(item != null && id.StartsWith("@") && item.identifier == "item") item.identifier="corp_presence_"+id.Substring(1);return item;}public static string IdOf(GameItem item)=>item.identifier;public static GameItem Make(string id)=>DirectoryMaster.Current is not null ? ItemRegistry.Create("corp_presence_"+id) : id.StartsWith("crate_")?(RegisteredCrates.Contains(id)?Crates.CreateShell():null):Factory();}


static class PastelCo {public const int TrafficFee=10,RebatePeriod=7;public static GameItem GenuineHemingway(bool limited=false)=>Goods.Factory();}
class CarmichaelCo:Company {public static GameItem MakeGenuine(string id)=>Goods.Factory();}
static class MeridianCo {public static GameItem MakeNew(string id)=>Goods.Factory();public static GameItem MakeRefurbished(string id)=>Goods.Factory();}
static class DavreCo {public static GameItem MakePrebuilt(string id)=>Goods.Factory();}
class SpacerCo:Company {public const int MutualFee=10;public static GameItem MakeGun(string id)=>Goods.Factory();public static string RollModBox()=>"a";}
static class Settings {public static bool OrderEvents=true,OrderLimits=true,MaliceMode;}
static class L
{
    public static bool En;
    public static string T(string zh, string en) => En ? en : zh;
    public static string Translate(FormattableString text) => text.ToString();
    public static string K(string key, string zh, string en) => T(zh, en);
    public static string F(string key, string zh, string en, params object[] args) => string.Format(T(zh, en), args);
    public static string K(string key, string zh, FormattableString en) => En ? en.ToString() : zh;
    public static string K(string key, FormattableString zh, FormattableString en) =>
        (En ? en : zh).ToString();
}
static class ModLog {public static void Warn(string s){}public static void Info(string s){}}
static class Ext {public static T Ask<T>(string s,Func<T> f,T other)=>f();}
static class StorePlacement {public static bool Destroyed(GameItem i)=>i.DestroyCount>0;}
class StoreEvent {public string identifier;}
class EventManager {public List<StoreEvent> GetActiveEvents()=>new();}
class StoreStation {public static int Day;public static StoreStation Instance=new();public EventManager storeEventManager=new();public static int GetDayCounter()=>Day;}
}
