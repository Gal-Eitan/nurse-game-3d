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
# בסיסי URL אפשריים של Unity Cloud Save Files Admin API
FILES_BASE_CANDIDATES = [
    f"https://services.api.unity.com/cloud-save/v1/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}",
    f"https://services.api.unity.com/cloud-save/v1/files/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}",
    f"https://services.api.unity.com/cloud-save/v1/data/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}",
]


def get_all_players():
    """מושך את רשימת כל השחקנים דרך Player Identity Admin API עם הגנה מלולאה אינסופית."""
    players = []
    seen_ids = set()
    after = None

    for page in range(1, 51):
        params = {"limit": 100}
        if after:
            params["after"] = after

        print(f"  Fetching players page {page} (after={after})...", flush=True)
        resp = requests.get(IDENTITY_URL, headers=HEADERS, params=params, timeout=30)
        resp.raise_for_status()
        data = resp.json()

        results = data.get("results", [])
        if not results:
            break

        new_count = 0
        for item in results:
            player_id = item.get("id")
            if player_id and player_id not in seen_ids:
                seen_ids.add(player_id)
                players.append(player_id)
                new_count += 1

        if new_count == 0:
            break

        next_link = data.get("links", {}).get("next")
        if not next_link:
            break
        after = next_link

    return players


def get_player_files(player_id):
    """מאתר את ה-endpoint התקין של Player Files ומחזיר (base_url, [keys])."""
    for base_url in FILES_BASE_CANDIDATES:
        url = f"{base_url}/players/{player_id}/files"
        resp = requests.get(url, headers=HEADERS, timeout=30)
        print(f"  [Try] {url} -> status={resp.status_code}", flush=True)
        if resp.status_code == 200:
            data = resp.json()
            keys = [f.get("key") for f in data.get("results", []) if f.get("key")]
            return base_url, keys
    return None, []


def download_player_file(base_url, player_id, file_key):
    """מוריד את התוכן של קובץ ספציפי של שחקן."""
    url = f"{base_url}/players/{player_id}/files/{file_key}"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    if resp.status_code == 404:
        return None
    resp.raise_for_status()
    return resp.text


def append_records(all_shifts, player_id, raw_content, source_key):
    try:
        parsed = json.loads(raw_content)
    except json.JSONDecodeError as e:
        print(f"  Warning: Could not parse {source_key} for {player_id}: {e}", flush=True)
        return

    items = parsed if isinstance(parsed, list) else [parsed]
    for entry in items:
        if isinstance(entry, dict):
            entry.setdefault("playerId", player_id)
            entry.setdefault("fileName", source_key)
            all_shifts.append(entry)


def main():
    print(f"Fetching players for project {PROJECT_ID} (env: {ENVIRONMENT_ID})...", flush=True)
    players = get_all_players()
    print(f"Found {len(players)} player(s).", flush=True)

    all_shifts = []

    for player_id in players:
        base_url, file_keys = get_player_files(player_id)
        print(f"  Player {player_id} keys: {file_keys}", flush=True)
        if not base_url:
            continue

        for key in file_keys:
            print(f"  Downloading {key} for player {player_id}...", flush=True)
            raw_content = download_player_file(base_url, player_id, key)
            if raw_content:
                append_records(all_shifts, player_id, raw_content, key)

    output_path = "all_shifts.json"
    with open(output_path, "w", encoding="utf-8") as f:
        json.dump(all_shifts, f, indent=2, ensure_ascii=False)

    print(f"Done! Saved {len(all_shifts)} shift record(s) to {output_path}.", flush=True)


if __name__ == "__main__":
    main()
