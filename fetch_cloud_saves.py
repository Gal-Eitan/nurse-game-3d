import base64
import json
import os
import sys
import requests

PROJECT_ID = os.environ.get("UNITY_PROJECT_ID")
ENVIRONMENT_ID = os.environ.get("UNITY_ENVIRONMENT_ID")
KEY_ID = os.environ.get("UNITY_KEY_ID")
KEY_SECRET = os.environ.get("UNITY_KEY_SECRET")

if not all([PROJECT_ID, ENVIRONMENT_ID, KEY_ID, KEY_SECRET]):
    print("Error: Missing one or more required environment variables.", file=sys.stderr)
    sys.exit(1)

credentials = f"{KEY_ID}:{KEY_SECRET}"
encoded_creds = base64.b64encode(credentials.encode("utf-8")).decode("utf-8")
HEADERS = {
    "Authorization": f"Basic {encoded_creds}",
    "Accept": "application/json",
}

IDENTITY_URL = f"https://services.api.unity.com/player-identity/v1/projects/{PROJECT_ID}/users"
FILES_BASE_URL = f"https://services.api.unity.com/cloud-save/v1/files/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}"


def extract_player_name(item):
    """מנסה לחלץ את שם השחקן או ה-username מתוך אובייקט משתמש של Unity."""
    # 1. שדות ישירים
    for key in ("name", "displayName", "username"):
        if item.get(key):
            return item[key]

    # 2. מתוך usernamePasswordLoginMetadata (השדה האמיתי של Unity)
    up_meta = item.get("usernamePasswordLoginMetadata")
    if isinstance(up_meta, dict) and up_meta.get("username"):
        return up_meta["username"]

    # 3. מתוך usernameInfo (למקרה של גרסאות ישנות)
    username_info = item.get("usernameInfo")
    if isinstance(username_info, dict) and username_info.get("username"):
        return username_info["username"]

    # 4. מתוך user / profile מקונן
    for nested_key in ("user", "profile"):
        nested = item.get(nested_key)
        if isinstance(nested, dict):
            found = extract_player_name(nested)
            if found:
                return found

    # 5. מתוך רשימת externalIds (אם יש)
    for ext in item.get("externalIds") or []:
        if isinstance(ext, dict) and ext.get("externalId"):
            return ext["externalId"]

    return None


def get_player_details(player_id):
    """שולף את פרטי השחקן הבודד כדי לקבל את ה-username / שם התצוגה."""
    url = f"{IDENTITY_URL}/{player_id}"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    if resp.status_code != 200:
        print(f"  [User Detail] {player_id} -> status={resp.status_code}", flush=True)
        return None
    data = resp.json()
    return extract_player_name(data)


def get_all_players():
    """מושך את כל השחקנים ומחזיר מילון של {player_id: player_name}."""
    players = {}
    after = None

    for page in range(1, 51):
        params = {"limit": 100}
        if after:
            params["after"] = after

        resp = requests.get(IDENTITY_URL, headers=HEADERS, params=params, timeout=30)
        resp.raise_for_status()
        data = resp.json()

        results = data.get("results", [])
        if not results:
            break

        new_count = 0
        for item in results:
            player_id = item.get("id")
            if player_id and player_id not in players:
                name = extract_player_name(item)
                if not name:
                    name = get_player_details(player_id)
                players[player_id] = name
                new_count += 1

        if new_count == 0:
            break

        next_link = data.get("links", {}).get("next")
        if not next_link:
            break
        after = next_link

    return players


def get_player_files(player_id):
    """מושך את רשימת שמות הקבצים (keys) של שחקן."""
    url = f"{FILES_BASE_URL}/players/{player_id}/items"
    resp = requests.get(url, headers=HEADERS, params={"pageSize": 100}, timeout=30)
    print(f"  [List] {player_id} -> status={resp.status_code}", flush=True)
    if resp.status_code == 404:
        return []
    resp.raise_for_status()
    data = resp.json()
    results = data.get("results", [])
    return [f.get("key") for f in results if f.get("key")]


def download_player_file(player_id, file_key):
    """מוריד את התוכן של קובץ JSON ספציפי דרך ה-signedUrl ש-Unity מחזירה."""
    url = f"{FILES_BASE_URL}/players/{player_id}/items/{file_key}"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    if resp.status_code == 404:
        return None
    resp.raise_for_status()

    meta = resp.json()
    signed_url = meta.get("signedUrl")
    if not signed_url:
        return resp.text

    file_resp = requests.get(signed_url, timeout=30)
    file_resp.raise_for_status()
    return file_resp.text


def main():
    print("Fetching players...", flush=True)
    players = get_all_players()
    print(f"Found {len(players)} player(s): {players}", flush=True)

    all_players_data = []

    for player_id, player_name in players.items():
        print(f"\n--- Player: {player_id} (name: {player_name}) ---", flush=True)
        file_keys = get_player_files(player_id)
        print(f"  Found {len(file_keys)} file(s): {file_keys}", flush=True)

        player_files = []

        for key in file_keys:
            if not key.endswith(".json"):
                continue

            print(f"  Downloading {key}...", flush=True)
            raw_content = download_player_file(player_id, key)
            if not raw_content:
                continue

            try:
                parsed = json.loads(raw_content)
            except json.JSONDecodeError as e:
                print(f"  Warning: Could not parse {key}: {e}", flush=True)
                continue

            items = parsed if isinstance(parsed, list) else [parsed]
            for entry in items:
                if isinstance(entry, dict):
                    file_record = {"fileName": key}
                    file_record.update(entry)
                    player_files.append(file_record)

        all_players_data.append({
            "playerId": player_id,
            "playerName": player_name or "Unknown",
            "files": player_files,
        })

    output_path = "all_shifts.json"
    with open(output_path, "w", encoding="utf-8") as f:
        json.dump(all_players_data, f, indent=2, ensure_ascii=False)

    print(f"\nDone! Saved {len(all_players_data)} player(s) to {output_path}.", flush=True)


if __name__ == "__main__":
    main()
