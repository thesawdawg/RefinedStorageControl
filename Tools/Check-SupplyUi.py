"""Read-only M5 layout/registration checks. Native fonts/scale/interaction need game QA."""
import csv
import re
from pathlib import Path
from xml.etree import ElementTree as ET

root = Path(__file__).resolve().parent.parent
windows = ET.parse(root / "Mod/Config/XUi_InGame/windows.xml").getroot()
window = windows.find(".//window[@name='windowRscSupply']")
assert window is not None, "Supply window missing"
assert int(window.get("width")) == 1040 and int(window.get("height")) <= 940
assert window.get("controller") == "RefinedStorageControl.Game.UI.RscSupply, RefinedStorageControl"
content = window.find("rect[@name='content']")
assert content is not None
assert int(content.get("height")) + 46 <= int(window.get("height"))
boxes = []


def walk(parent, offset_x=0, offset_y=0):
    for element in parent:
        if element.tag not in ("rect", "simplebutton", "textfield", "label"):
            continue
        x, y = map(int, element.get("pos", "0,0").split(","))
        x, y = offset_x + x, offset_y - y
        width, height = int(element.get("width", "0")), int(element.get("height", "0"))
        assert 0 <= x and x + width <= 1040 and 0 <= y and y + height <= int(content.get("height")), element.attrib
        if element.tag == "rect":
            walk(element, x, y)
        else:
            assert width > 0 and height > 0, element.attrib
            boxes.append((x, y, width, height, element.get("name")))


walk(content)
for index, a in enumerate(boxes):
    for b in boxes[index + 1:]:
        overlap = (min(a[0] + a[2], b[0] + b[2]) > max(a[0], b[0])
                   and min(a[1] + a[3], b[1] + b[3]) > max(a[1], b[1]))
        assert not overlap, (a, b)

with (root / "Mod/Config/Localization.csv").open(encoding="utf-8-sig", newline="") as stream:
    keys = [row[0] for row in csv.reader(stream) if row]
assert len(keys) == len(set(keys)), "Duplicate localization keys"
for element in window.iter():
    for key in ("text_key", "caption_key"):
        if key in element.attrib:
            assert element.get(key) in keys, element.attrib
names = [element.get("name") for element in window.iter() if element.get("name")]
assert len(names) == len(set(names)), "Duplicate supply child IDs"
for prefix in ("project", "stock", "line"):
    for i in range(6):
        assert prefix + str(i) in names
for name in ("supplyTitle", "supplyPerson", "supplyTarget", "supplyCount", "createBoard", "allow", "revoke",
             "createRequest", "cancelRequest", "addLine", "contribute", "selectedPrev", "selectedNext"):
    assert name in names, name
assert content.find("rect[@name='membership']").get("visible") == "{owner}"
assert content.find("rect[@name='activity']").get("visible") == "{member}"

controller = (root / "Source/Game/UI/XUiC_RscSupply.cs").read_text(encoding="utf-8-sig")
for name in re.findall(r'(?:Button|GetChildById)\("([^"]+)"', controller):
    # Loops append row numbers to the three list prefixes.
    assert name in names or name in ("project", "stock", "line"), name
for element in window.iter():
    for attribute in ("text", "caption", "tooltip", "visible", "enabled"):
        for binding in re.findall(r"\{(\w+)\}", element.get(attribute, "")):
            assert ('case "' + binding + '"') in controller or re.fullmatch(r"(?:project|stock|line)Row[0-5]", binding), binding

groups = ET.parse(root / "Mod/Config/XUi_InGame/xui.xml").getroot()
assert groups.find(".//window_group[@name='rscSupply']/window[@name='windowRscSupply']") is not None
terminal = windows.find(".//window[@name='windowRscTerminal']")
header = terminal.find("rect[@name='header']")
header_boxes = []
for name in ("btnStock", "btnLoadouts", "btnRecovery", "btnSupply"):
    element = header.find(f"simplebutton[@name='{name}']")
    assert element is not None, name
    x, y = map(int, element.get("pos").split(","))
    width = int(element.get("width"))
    assert 0 <= x and x + width <= int(terminal.get("width"))
    assert 0 <= -y and -y + int(element.get("height")) <= int(header.get("height"))
    assert element.get("caption_key") in keys
    header_boxes.append((x, x + width, name))
header_boxes.sort()
assert all(a[1] <= b[0] for a, b in zip(header_boxes, header_boxes[1:])), header_boxes
title = header.find("label[@text='{title}']")
assert title is not None and int(title.get("width")) >= 200
assert 44 + int(title.get("width")) <= header_boxes[0][0], "Terminal title overlaps actions"
assert windows.find(".//window[@name='windowRscStock']") is not None, "M4 window lost"
assert groups.find(".//window_group[@name='rscStock']/window[@name='windowRscStock']") is not None, "M4 group lost"
print(f"PASS: {len(boxes)} supply controls/labels in bounds without overlap; IDs, bindings, localization and group resolve.")
print("PASS: terminal title and Keep stock / Loadouts / Recovery / Supply actions fit; M4 registration preserved.")
print("Static evidence only: native fonts, scale, custody and Steam interaction remain unverified.")
