"""Read-only static M4 UI checks. Native fonts, scale and interaction still need game QA."""
import csv
from pathlib import Path
from xml.etree import ElementTree as ET

root = Path(__file__).resolve().parent.parent
windows = ET.parse(root / "Mod/Config/XUi_InGame/windows.xml").getroot()
window = windows.find(".//window[@name='windowRscStock']")
assert window is not None, "Keep-stock window missing"
content = window.find("rect[@name='content']")
assert content is not None, "Keep-stock content missing"
boxes = []
for element in content:
    if element.tag not in ("simplebutton", "textfield", "label"):
        continue
    x, y = map(int, element.attrib["pos"].split(","))
    y = -y
    width, height = int(element.attrib["width"]), int(element.attrib["height"])
    assert 0 <= x and x + width <= 1040 and 0 <= y and y + height <= 874, element.attrib
    boxes.append((x, y, width, height, element.get("name") or element.get("text") or element.get("text_key")))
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
assert len(names) == len(set(names)), "Duplicate UI child IDs"
groups = ET.parse(root / "Mod/Config/XUi_InGame/xui.xml").getroot()
assert groups.find(".//window_group[@name='rscStock']/window[@name='windowRscStock']") is not None
print(f"PASS: {len(boxes)} stock UI controls/labels in bounds without overlap; localization, IDs and group resolve.")
print("Static evidence only: native font/scale/interaction acceptance remains open.")
