using System.Reflection;
using Newtonsoft.Json;

var assembly = Assembly.Load("CorpPresence");
var retirement = assembly.GetType("CorpPresence.IndustrialRetirement", true)!;
object Call(string name, params object[] args) => retirement.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args)!;
int passed = 0;
void Check(bool value, string message) { if (!value) throw new Exception(message); passed++; }
SaveItemNode Node(long uuid, string id, params (long Child, int Slot)[] children) => new()
{
    uuid = uuid, uniqueId = (int)uuid, identifier = id, unitCount = 1,
    itemState = new TagSystem().EnableTag("IS_OWNED_TAG"),
    childItems = children.Select(c => c.Child).ToList(),
    childItemInventoryNode = children.Select(c => c.Slot).ToList()
};
void Migrate(List<SaveItemNode> nodes, bool preview = false) => Call("MigrateNodes", nodes, preview);

var container = Node(1, "corp_presence_mineral_crusher", (2, 2), (3, 3), (4, 4));
container.itemState.EnableTag("STANDARD_MACHINE_TAG");
var battery = Node(2, "energy_credit");
var powder = Node(3, "corp_presence_powder_box");
var ingot = Node(4, "metal_ingot");
var nodes = new List<SaveItemNode> { container, battery, powder, ingot };
Migrate(nodes);
Check(nodes.Count == 3 && !nodes.Contains(powder), "Industrial material not removed");
Check(container.identifier == "corp_presence_industrial_recovery", "Industrial machine not retired");
Check(container.childItems.SequenceEqual(new long[] { 2, 4 }), "Ordinary contents lost");
Check(container.childItemInventoryNode.SequenceEqual(new[] { 2, 4 }), "Distinct child slots flattened");
Check(!container.itemState.IsTag("STANDARD_MACHINE_TAG"), "Recovery box retained machine state");
Check(container.itemState.IsTag("IS_OWNED_TAG"), "Ownership lost");
var first = JsonConvert.SerializeObject(nodes);
Migrate(nodes);
Check(first == JsonConvert.SerializeObject(nodes), "Migration is not idempotent");

var outer = Node(10, "corp_presence_folded_factory", (11, 2));
nodes = new() { outer, Node(11, "corp_presence_powder_box") };
Migrate(nodes);
Check(nodes.Count == 0, "Empty nested industrial containers retained");

var anvil = Node(20, "corp_presence_forge_anvil", (21, 2), (24, 3), (22, 4), (25, 5), (23, 6));
nodes = new() { anvil, Node(21, "energy_credit"), Node(22, "corp_presence_custom_saber"), Node(23, "metal_ingot"),
    Node(24, "metal_ingot"), Node(25, "common_electronic") };
Migrate(nodes, true);
Check(anvil.childItemInventoryNode.SequenceEqual(new[] { 2, 8, 5, 9, 7 })
    && anvil.childItems.SequenceEqual(new long[] { 21, 24, 22, 25, 23 }), "Preview anvil contents mapped incorrectly");
first = JsonConvert.SerializeObject(nodes);
Migrate(nodes, true);
Check(first == JsonConvert.SerializeObject(nodes), "Anvil slots remapped twice");
var standard = Node(30, "corp_presence_forge_anvil", (31, 4));
nodes = new() { standard, Node(31, "water_container") };
first = JsonConvert.SerializeObject(nodes);
Migrate(nodes);
Check(first == JsonConvert.SerializeObject(nodes), "Standard anvil changed");

var water = Node(40, "water_container");
water.itemState.EnableTag("PART_WATER").EnableTag("PART_CORP_CARTEL_MOSS").EnableTag("CURRENT_PART_CORP_CARTEL_MOSS");
nodes = new() { water };
Migrate(nodes);
Check(water.itemState.IsTag("PART_WATER") && !water.itemState.IsTag("PART_CORP_CARTEL_MOSS") && !water.itemState.IsTag("CURRENT_PART_CORP_CARTEL_MOSS"), "Mixed liquid cleanup touched water or retained industrial ingredients");
foreach (var id in new[] { "corp_presence_automation_retrofit", "corp_presence_production_work_bay", "corp_presence_forged_billet", "thirdparty_industrial_pump", "metal_ingot" })
    Check(!(bool)Call("Retired", id), "Nonindustrial item retired: " + id);
Check((bool)Call("Retired", "corp_presence_workshop_utility_knife"), "Hand tool omitted");

var rootType = assembly.GetType("CorpPresence.CorpState", true)!;
var root = JsonConvert.DeserializeObject("""{"RunId":"test","IndustrialEarlyAccess":true,"Workshop":{"anything":42},"Characters":{"lower_machinist":{},"milo":{"Chapter":3}},"Companies":{"lower_mutual":{},"pastel":{"Coop":100,"Orders":[{"Items":["@powder_box","@loose_cigarette"],"Cash":0},{"Items":[],"Cash":120}]}}} """, rootType)!;
Call("CleanState", root);
var result = Newtonsoft.Json.Linq.JObject.Parse(JsonConvert.SerializeObject(root));
Check(result["Workshop"] == null && result["Characters"]!["lower_machinist"] == null && result["Companies"]!["lower_mutual"] == null, "Industrial progression retained");
Check((int)result["Characters"]!["milo"]!["Chapter"]! == 3 && (int)result["Companies"]!["pastel"]!["Coop"]! == 100, "Ordinary progress changed");
Check((string)result["Companies"]!["pastel"]!["Orders"]![0]!["Items"]![0]! == "@loose_cigarette", "Mixed order lost ordinary goods");
Check((int)result["Companies"]!["pastel"]!["Orders"]![1]!["Cash"]! == 120, "Cash order changed");
first = JsonConvert.SerializeObject(root);
Call("CleanState", root);
Check(first == JsonConvert.SerializeObject(root), "State cleanup is not idempotent");
var foreign = Node(50, "thirdparty_machine");
foreign.childItemInventoryNode = null;
Migrate(new() { foreign });
Check(foreign.childItemInventoryNode == null, "Foreign malformed record changed");
var toRemove = Node(51, "corp_presence_powder_box");
var invalidAnvil = Node(52, "corp_presence_forge_anvil", (53, 99));
nodes = new() { toRemove, invalidAnvil, Node(53, "metal_ingot") };
first = JsonConvert.SerializeObject(nodes);
bool rejected = false;
try { Migrate(nodes, true); } catch (TargetInvocationException) { rejected = true; }
Check(rejected && first == JsonConvert.SerializeObject(nodes), "Invalid migration partially changed the graph");
RecoverySlotChecks.Run(retirement, Check);
Console.WriteLine($"PASS {passed} retirement checks against the built mod and native inventory and save types (no game runtime test)");
