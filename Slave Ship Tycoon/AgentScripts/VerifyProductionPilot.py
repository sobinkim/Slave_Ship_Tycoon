"""Read-only structural checks for the pilot and the narrowly scoped scene wiring."""
from pathlib import Path
import hashlib
import json
import re

ROOT = Path(__file__).resolve().parents[1]
PILOT = ROOT / "Assets/SB/Content/ProductionPilot"


def text(path):
    return Path(path).read_text(encoding="utf-8-sig")


def refs(content):
    return [(int(fid), guid) for fid, guid in re.findall(r"\{fileID: (-?\d+), guid: ([a-f0-9]{32}), type: \d+\}", content)]


def verify():
    manifest = json.loads(text(PILOT / "PilotManifest.json"))
    assets = {}
    duplicate_ids = set()
    metadata = list((ROOT / "Assets").rglob("*.meta"))
    # Copied ship prefabs use the existing package's world-space TextMeshPro component.
    metadata += list((ROOT / "Library/PackageCache").glob("com.unity.ugui*/Runtime/TMP/TextMeshPro.cs.meta"))
    for meta in metadata:
        match = re.search(r"^guid: ([a-f0-9]{32})$", text(meta), re.M)
        if not match:
            continue
        guid = match.group(1)
        if guid in assets:
            duplicate_ids.add(guid)
        assets[guid] = Path(str(meta)[:-5])
    created = [p for p in PILOT.rglob("*") if p.is_file() and p.suffix != ".meta"]
    external_count = 0
    for path in created:
        meta = Path(str(path) + ".meta")
        assert meta.exists(), f"Missing metadata: {path}"
        own_id = re.search(r"^guid: ([a-f0-9]{32})$", text(meta), re.M).group(1)
        assert own_id not in duplicate_ids, f"Duplicate new GUID: {path}"
        if path.suffix not in (".asset", ".prefab", ".mat"):
            continue
        content = text(path)
        ids = re.findall(r"^--- !u!\d+ &(-?\d+)", content, re.M)
        assert len(ids) == len(set(ids)), f"Duplicate local file IDs: {path}"
        for fid, guid in refs(content):
            if guid.startswith("0000000000000000"):
                continue
            assert guid in assets, f"Unknown external GUID in {path}: {guid}"
            target = assets[guid]
            assert target.exists(), f"Missing target: {target}"
            external_count += 1
            if target.suffix == ".asset":
                assert f"&{fid}\n" in text(target), f"Missing asset object {fid}: {target}"
            if target.suffix == ".prefab":
                target_text = text(target)
                if fid == 100100000:
                    continue  # Unity's implicit Prefab Asset object, used by m_SourcePrefab.
                if not re.search(r"^--- !u!\d+ &" + str(fid) + r"(?:\s|$)", target_text, re.M):
                    # The existing boss variant has a Unity-generated virtual Enemy ID.
                    assert target.name == "EnemyCrusherBoss.prefab" and fid == 7219382170170316925, f"Unresolved prefab reference: {path} -> {target}:{fid}"
                    canonical = text(ROOT / "Assets/SB/Data/StageEnemies/Layouts/Chapter_01/Chapter1_Boss.asset")
                    assert (fid, guid) in refs(canonical)
    assert len(manifest["escorts"]) == 6
    stable_ids = set()
    for row in manifest["escorts"]:
        path = ROOT / row["asset"]
        data = text(path)
        stable = re.search(r"^  _stableId: (.+)$", data, re.M).group(1)
        assert stable not in stable_ids
        stable_ids.add(stable)
        grade = int(re.search(r"^  _grade: (\d+)$", data, re.M).group(1))
        merge = re.search(r"^  mergeResult: (.+)$", data, re.M).group(1)
        if grade < 2:
            target = assets[refs(merge)[0][1]]
            assert int(re.search(r"^  _grade: (\d+)$", text(target), re.M).group(1)) == grade + 1
            assert target.name.split("_")[0] == path.name.split("_")[0]
        else:
            assert merge == "{fileID: 0}"
    for i, wave in enumerate(manifest["waves"], 1):
        content = text(ROOT / wave["asset"])
        slots = re.findall(r"^  - (\{fileID: .+\})$", content.split("  enemySlots:\n")[1], re.M)
        assert len(slots) == 12
        assert len([s for s in slots if s != "{fileID: 0}"]) == len(wave["formation"])
        assert f"  chapter: 1\n  stage: {i}\n" in content
    chapter = text(PILOT / "PilotChapter.asset")
    assert len(refs(chapter.split("  stages:\n")[1])) == 8
    for path, checksum in manifest["source_sha256"].items():
        assert hashlib.sha256((ROOT / path).read_bytes()).hexdigest() == checksum, f"Changed shared source: {path}"
    before = (ROOT / "Temp/ContentProduction-SampleScene.before.unity").read_bytes()
    after = (ROOT / "Assets/SB/Animations/Scenes/SampleScene.unity").read_bytes()
    scene = after.decode("utf-8-sig")
    new_component = re.search(r"^--- !u!114 &1424863260\r?\n.*?(?=^--- !u!|\Z)", scene, re.M | re.S)
    assert new_component
    fields = new_component.group(0)
    assert len(re.findall(r"^  - \{fileID: \d+\}", fields, re.M)) == 9
    restored = scene[:new_component.start()] + scene[new_component.end():]
    restored = restored.replace("  - component: {fileID: 1424863260}\r\n", "", 1).replace("  - component: {fileID: 1424863260}\n", "", 1)
    assert restored == before.decode("utf-8-sig"), "Unrelated scene document changed"
    report = {
        "status": "static checks passed",
        "created_pilot_files": len(created),
        "external_asset_references_checked": external_count,
        "escort_tiers": len(stable_ids),
        "new_enemy_stat_variants": len(manifest["enemies"]),
        "formations": len(manifest["waves"]),
        "scene_change": "one ChapterEnvironmentController, nine explicit renderer references; existing documents unchanged",
        "source_prefabs_and_material": "checksums unchanged",
        "editor_playmode": "not run: Unity Licensing Client initialization failed and Editor crashed",
        "expected_validator_notices": "two Rare prototype ships have no Epic merge target",
    }
    output = ROOT / "QA/ContentProduction-20261103.json"
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    verify()
