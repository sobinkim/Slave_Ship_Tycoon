"""Create an isolated content authoring pilot; never overwrite existing assets.

Fallback for this session's Unity Licensing Client failure. Run from project root.
All combat values are serialized as prefab Stat Overrides for Inspector editing.
"""
from pathlib import Path
import hashlib
import json
import re
import uuid

ROOT = Path(__file__).resolve().parents[1]
PILOT = Path("Assets/SB/Content/ProductionPilot")
NAMESPACE = uuid.UUID("d9b4306c-bbad-41dc-8295-a9a2c9a06a94")
HEADER = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"


def read(path):
    return (ROOT / path).read_text(encoding="utf-8-sig")


def guid(path):
    return re.search(r"^guid: ([a-f0-9]{32})$", read(str(path) + ".meta"), re.M).group(1)


def new_guid(path):
    return uuid.uuid5(NAMESPACE, Path(path).as_posix()).hex


def write_new(path, text):
    path = Path(path)
    full = ROOT / path
    if full.exists() or Path(str(full) + ".meta").exists():
        raise FileExistsError(f"Refusing to overwrite: {path}")
    full.parent.mkdir(parents=True, exist_ok=True)
    full.write_text(text, encoding="utf-8", newline="\n")
    importer = "NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n" if path.suffix == ".asset" else ""
    Path(str(full) + ".meta").write_text("fileFormatVersion: 2\nguid: " + new_guid(path) + "\n" + importer, encoding="utf-8")


def reference(path, file_id=11400000, asset_type=2):
    return f"{{fileID: {file_id}, guid: {guid(path)}, type: {asset_type}}}"


def asset(path, script, fields):
    name = Path(path).stem
    write_new(path, HEADER + "--- !u!114 &11400000\nMonoBehaviour:\n"
              "  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {fileID: 0}\n"
              "  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n"
              "  m_GameObject: {fileID: 0}\n  m_Enabled: 1\n  m_EditorHideFlags: 0\n"
              f"  m_Script: {{fileID: 11500000, guid: {guid(script)}, type: 3}}\n"
              f"  m_Name: {name}\n  m_EditorClassIdentifier: \n" + fields)


def blocks(text):
    return list(re.finditer(r"^--- !u!(\d+) &(-?\d+)(?: stripped)?\n(.*?)(?=^--- !u!|\Z)", text, re.M | re.S))


def clone_ship(source, target, display_name, multipliers, guid_paths):
    text = read(source)
    stat_guid = guid("Assets/SB/Scripts/Ship/ShipStatCompo.cs")
    stat = next(m for m in blocks(text) if f"guid: {stat_guid}," in m.group(3))
    chunk = stat.group(0)
    values = {}
    for field, multiplier in zip(("_health_Stat", "_attackDamage_Stat", "_attackSpeed_Stat"), multipliers):
        stat_id = re.search(rf"  {field}: .*guid: ([a-f0-9]{{32}})", chunk).group(1)
        pattern = rf"(    - stat: .*guid: {stat_id},.*\n)      useOverride: ([01])\n      overrideBaseValue: ([^\n]+)"
        entry = re.search(pattern, chunk)
        if entry is None:
            raise ValueError(f"Missing explicit stat slot {field}: {source}")
        base = float(entry.group(3)) if entry.group(2) == "1" else float(re.search(
            r"^  baseValue: ([^\n]+)", read(guid_paths[stat_id]), re.M).group(1))
        value = round(base * multiplier, 4)
        chunk = re.sub(pattern, lambda m: m.group(1) + f"      useOverride: 1\n      overrideBaseValue: {value:g}", chunk, count=1)
        values[field] = value
    text = text[:stat.start()] + chunk + text[stat.end():]
    entity = next(m for m in blocks(text) if "\n  entityName:" in m.group(3) and "\n  _myShipType:" in m.group(3))
    entity_id = int(entity.group(2))
    go = re.search(r"  m_GameObject: \{fileID: (-?\d+)", entity.group(3)).group(1)
    text = re.sub(r"(?m)^  entityName: .*", lambda _: "  entityName: " + json.dumps(display_name, ensure_ascii=True), text, count=1)
    root_block = next(m for m in blocks(text) if m.group(1) == "1" and m.group(2) == go)
    new_root = re.sub(r"(?m)^  m_Name: .*", "  m_Name: " + Path(target).stem, root_block.group(0), count=1)
    text = text[:root_block.start()] + new_root + text[root_block.end():]
    text = text.replace(guid(source), new_guid(target))
    write_new(target, text)
    return entity_id, values


def build():
    if (ROOT / PILOT).exists():
        raise FileExistsError("ProductionPilot already exists. Edit the created assets in Inspector; do not regenerate over them.")
    # Record sources before creating data. Shared source prefabs and stats remain unchanged.
    guid_paths = {}
    for meta in (ROOT / "Assets").rglob("*.meta"):
        match = re.search(r"^guid: ([a-f0-9]{32})$", meta.read_text(encoding="utf-8-sig"), re.M)
        if match:
            guid_paths[match.group(1)] = Path(str(meta.relative_to(ROOT))[:-5])
    script_paths = [
        "Assets/SB/Scripts/Stage/ChapterEnvironmentProfile.cs",
        "Assets/SB/Scripts/Visual/ChapterEnvironmentController.cs",
    ]
    for script in script_paths:
        if not (ROOT / (script + ".meta")).exists():
            (ROOT / (script + ".meta")).write_text("fileFormatVersion: 2\nguid: " + new_guid(script) + "\n", encoding="utf-8")
    manifest = {"status": "prototype; not playtested or approved balance", "escorts": [], "enemies": [], "waves": []}
    ship_script = "Assets/SB/Scripts/Fleet/EscortShipData.cs"
    grades = [("Common", (1, 1, 1)), ("Uncommon", (1.3, 1.25, 1.1)), ("Rare", (1.7, 1.6, 1.2))]
    families = [
        ("Gunship", "포격선", "Assets/SB/Data/PlayerFleet/EscortShips/Escort_A.asset", "Assets/SB/Prefabs/PlayerShips/Test/TestEscort_A.prefab"),
        ("Defender", "방어함", "Assets/SB/Data/PlayerFleet/EscortShips/Escort_IroncladDefender.asset", "Assets/SB/Prefabs/PlayerShips/IroncladDefender.prefab"),
    ]
    data_paths = []
    for family, display, source_data, source_prefab in families:
        original_data = read(source_data)
        icon = re.search(r"^  _icon: (.+)$", original_data, re.M).group(1)
        for grade_index, (grade, multipliers) in enumerate(grades):
            prefab_path = PILOT / "Escorts" / f"{family}_{grade}.prefab"
            data_path = PILOT / "Escorts" / f"{family}_{grade}.asset"
            entity_id, values = clone_ship(source_prefab, prefab_path, f"{display} {grade}", multipliers, guid_paths)
            next_ref = "{fileID: 0}"
            if grade_index + 1 < len(grades):
                target = PILOT / "Escorts" / f"{family}_{grades[grade_index+1][0]}.asset"
                next_ref = f"{{fileID: 11400000, guid: {new_guid(target)}, type: 2}}"
            asset(data_path, ship_script, f"  _stableId: pilot_{family.lower()}_{grade.lower()}\n"
                  f"  _displayName: {json.dumps(display + ' ' + grade, ensure_ascii=True)}\n  _icon: {icon}\n"
                  f"  _grade: {grade_index}\n  _shipPrefab: {reference(prefab_path, entity_id, 3)}\n  mergeResult: {next_ref}\n")
            data_paths.append(data_path)
            manifest["escorts"].append({"asset": data_path.as_posix(), "multipliers": multipliers, "stats": values})
    # Preserve deterministic same-grade batch order: gun then defender for each grade.
    ordered = [data_paths[i] for i in (0, 3, 1, 4, 2, 5)]
    asset(PILOT / "PilotEscortCatalog.asset", "Assets/SB/Scripts/Fleet/EscortShipCatalog.cs", "  _ships:\n" + "".join("  - " + reference(p) + "\n" for p in ordered))
    asset(PILOT / "PilotGachaTable.asset", "Assets/SB/Scripts/Fleet/EscortGachaTable.cs", "  _entries:\n" + "".join("  - _shipData: " + reference(p) + "\n    _weight: 1\n" for p in ordered[:2]))
    main_ship = re.search(r"^  mainShipPrefab: (.+)$", read("Assets/SB/Data/PlayerFleet/TestPlayerFleetLoadout.asset"), re.M).group(1)
    for grade, _ in grades:
        refs = []
        for family in ("Gunship", "Defender"):
            data_text = read(PILOT / "Escorts" / f"{family}_{grade}.asset")
            refs.append(re.search(r"^  _shipPrefab: (.+)$", data_text, re.M).group(1))
        slots = [refs[0], refs[1], "{fileID: 0}", "{fileID: 0}", refs[0], refs[1], "{fileID: 0}", "{fileID: 0}"]
        asset(PILOT / f"PilotFleet_{grade}.asset", "Assets/SB/Scripts/Stage/PlayerFleetLoadout.cs", f"  mainShipPrefab: {main_ship}\n  escortShipPrefabs:\n" + "".join("  - " + r + "\n" for r in slots))

    enemy_source = "Assets/SB/Prefabs/EnemyShips/EnemyGunship.prefab"
    enemy_refs = {}
    for name, label, factors in [("LightGunship", "경량 속사 포격선", (.7, .75, 1.5)), ("HeavyGunship", "중형 단발 포격선", (1.6, 1.8, .65))]:
        path = PILOT / "Enemies" / (name + ".prefab")
        file_id, values = clone_ship(enemy_source, path, label, factors, guid_paths)
        enemy_refs[name] = reference(path, file_id, 3)
        manifest["enemies"].append({"prefab": path.as_posix(), "source": enemy_source, "stats": values, "art": "shared prototype art"})
    for name, file_name in [("Defender", "EnemyIroncladDefender"), ("Raider", "EnemyHarpoonRaider"), ("Healer", "EnemyHealingSupportShip"), ("Smoke", "EnemySmokeSupportShip"), ("Boss", "EnemyCrusherBoss")]:
        path = f"Assets/SB/Prefabs/EnemyShips/{file_name}.prefab"
        if name == "Boss":
            # Reuse the Editor-serialized virtual component ID of this Prefab Variant.
            canonical = read("Assets/SB/Data/StageEnemies/Layouts/Chapter_01/Chapter1_Boss.asset")
            enemy_refs[name] = re.search(r"\{fileID: -?\d+, guid: " + guid(path) + r", type: 3\}", canonical).group(0)
        else:
            entity = next(m for m in blocks(read(path)) if "\n  entityName:" in m.group(3) and "\n  _myShipType:" in m.group(3))
            enemy_refs[name] = reference(path, int(entity.group(2)), 3)
    recipes = [
        ("01_Baseline", "기본 화력 확인", {0: "LightGunship", 6: "LightGunship"}),
        ("02_HeavyIntroduction", "강한 단발 공격 소개", {3: "HeavyGunship"}),
        ("03_ProtectionIntroduction", "인접 후열 보호 소개", {3: "Defender", 4: "HeavyGunship"}),
        ("04_ProtectedFirepower", "두 행의 보호된 포격선", {0: "Defender", 1: "HeavyGunship", 6: "Defender", 7: "LightGunship"}),
        ("05_RaiderIntroduction", "보호 우회 공격 소개", {0: "LightGunship", 8: "Raider"}),
        ("06_HealingPriority", "보호받는 회복함 우선순위", {0: "LightGunship", 3: "Defender", 4: "Healer", 9: "LightGunship"}),
        ("07_SmokePriority", "연막과 포격 조합", {0: "LightGunship", 3: "Defender", 4: "Smoke", 7: "HeavyGunship"}),
        ("08_Combined", "방어·회복·습격 복합 편성", {0: "Defender", 1: "Healer", 3: "HeavyGunship", 8: "Raider", 9: "LightGunship"}),
        ("09_Boss", "지역 전술 종합 (보스)", {0: "Defender", 1: "Healer", 3: "Boss", 8: "Smoke", 9: "LightGunship"}),
    ]
    wave_paths = []
    for i, (name, task, formation) in enumerate(recipes, 1):
        path = PILOT / "Waves" / (name + ".asset")
        slots = "".join("  - " + enemy_refs[formation[slot]] + "\n" if slot in formation else "  - {fileID: 0}\n" for slot in range(12))
        asset(path, "Assets/SB/Scripts/Stage/StageEnemyLayout.cs", f"  chapter: 1\n  stage: {i}\n  encounterFocusSlot: {3 if i==9 else -1}\n  enemySlots:\n" + slots)
        wave_paths.append(path)
        manifest["waves"].append({"asset": path.as_posix(), "task": task, "formation": formation})
    # Visual presets use identical sea shader and leave scrolling geometry untouched.
    original_material = "Assets/SB/Art/Materials/Sea/CartoonSea_Preview.mat"
    sea_path = PILOT / "Environments" / "MistSea.mat"
    sea_text = read(original_material).replace("m_Name: CartoonSea_Preview", "m_Name: MistSea")
    for color, rgba in {"_FarColor": (.28, .43, .48, 1), "_NearColor": (.07, .22, .29, 1)}.items():
        sea_text = re.sub(rf"(- {color}: )\{{[^}}]+\}}", lambda m: m.group(1) + "{r: %s, g: %s, b: %s, a: %s}" % rgba, sea_text)
    write_new(sea_path, sea_text)
    env_script = "Assets/SB/Scripts/Stage/ChapterEnvironmentProfile.cs"
    for name, tint, material in [("OpenSea", (1, 1, 1), original_material), ("MistCoast", (.72, .8, .85), sea_path)]:
        color = "{r: %s, g: %s, b: %s, a: 1}" % tint
        asset(PILOT / "Environments" / (name + ".asset"), env_script,
              f"  skySprite: {{fileID: 0}}\n  skyTint: {color}\n  distantSprite: {{fileID: 0}}\n  distantTint: {color}\n  seaMaterial: {reference(material,2100000)}\n")
    chapter_path = PILOT / "PilotChapter.asset"
    asset(chapter_path, "Assets/SB/Scripts/Stage/ChapterContainer.cs", "  chapter: 1\n  routeType: 0\n  enemyFaction: 1\n"
          f"  environmentProfile: {reference(PILOT / 'Environments/OpenSea.asset')}\n  bossLayout: {reference(wave_paths[-1])}\n  stages:\n" + "".join("  - " + reference(p) + "\n" for p in wave_paths[:-1]))
    asset(PILOT / "PilotChapterDatabase.asset", "Assets/SB/Scripts/Stage/ChapterDatabase.cs", "  chapters:\n  - " + reference(chapter_path) + "\n")
    # New files only. Source checksums allow verifying that shared art/stats were not edited.
    manifest["source_sha256"] = {p: hashlib.sha256((ROOT / p).read_bytes()).hexdigest() for p in [f[3] for f in families] + [enemy_source, original_material]}
    write_new(PILOT / "PilotManifest.json", json.dumps(manifest, ensure_ascii=False, indent=2) + "\n")
    for folder in sorted((ROOT / PILOT).rglob("*")):
        if folder.is_dir() and not Path(str(folder) + ".meta").exists():
            Path(str(folder) + ".meta").write_text("fileFormatVersion: 2\nguid: " + new_guid(folder.relative_to(ROOT)) + "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n", encoding="utf-8")
    Path(str(ROOT / PILOT) + ".meta").write_text("fileFormatVersion: 2\nguid: " + new_guid(PILOT) + "\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n", encoding="utf-8")
    print(f"Created pilot: {len(manifest['escorts'])} escort tiers, {len(manifest['enemies'])} enemy variants, {len(manifest['waves'])} formations.")


if __name__ == "__main__":
    build()
