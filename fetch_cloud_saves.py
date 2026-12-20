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

# יצירת כותרת Basic Auth מתוך Service Account Key ID ו-Secret
credentials = f"{KEY_ID}:{KEY_SECRET}"
encoded_creds = base64.b64encode(credentials.encode("utf-8")).decode("utf-8")
HEADERS = {
    "Authorization": f"Basic {encoded_creds}",
    "Accept": "application/json",
}

BASE_URL = f"https://services.api.unity.com/cloud-save/v1/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}"


def get_all_players():
    """מושך את רשימת כל ה-Player IDs שיש להם קבצים/שמירות בסביבה."""
    players = []
    after = None

    while True:
        params = {"limit": 100}
        if after:
            params["after"] = after

        url = f"{BASE_URL}/players"
        resp = requests.get(url, headers=HEADERS, params=params, timeout=30)
        resp.raise_for_status()
        data = resp.json()

        results = data.get("results", [])
        for item in results:
            player_id = item.get("playerId") or item.get("id")
            if player_id:
                players.append(player_id)

        after = data.get("links", {}).get("next")
        if not after or not results:
            break

    return players


def get_player_files(player_id):
    """מושך את רשימת שמות הקבצים (keys) של שחקן ספציפי."""
    url = f"{BASE_URL}/players/{player_id}/files"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    if resp.status_code == 404:
        return []
    resp.raise_for_status()
    data = resp.json()
    return [f.get("key") for f in data.get("results", []) if f.get("key")]


def download_player_file(player_id, file_key):
    """מוריד את התוכן של קובץ JSON ספציפי של שחקן."""
    url = f"{BASE_URL}/players/{player_id}/files/{file_key}"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    if resp.status_code == 404:
        return None
    resp.raise_for_status()
    return resp.text


def main():
    print(f"Fetching players for project {PROJECT_ID} (env: {ENVIRONMENT_ID})...")
    players = get_all_players()
    print(f"Found {len(players)} player(s).")

    all_shifts = []

    for player_id in players:
        file_keys = get_player_files(player_id)
        for key in file_keys:
            if not key.endswith(".json"):
                continue

            print(f"  Downloading {key} for player {player_id}...")
            raw_content = download_player_file(player_id, key)
            if not raw_content:
                continue

            try:
                parsed = json.loads(raw_content)
            except json.JSONDecodeError as e:
                print(f"  Warning: Could not parse {key} for {player_id}: {e}")
                continue

            # תמיכה גם במערך (shifts_history.json) וגם בקובץ משחק בודד
            items = parsed if isinstance(parsed, list) else [parsed]
            for entry in items:
                if isinstance(entry, dict) and "shiftResult" in entry:
                    entry.setdefault("playerId", player_id)
                    all_shifts.append(entry)

    output_path = "all_shifts.json"
    with open(output_path, "w", encoding="utf-8") as f:
        json.dump(all_shifts, f, indent=2, ensure_ascii=False)

    print(f"Done! Saved {len(all_shifts)} shift record(s) to {output_path}.")


if __name__ == "__main__":
    main()
