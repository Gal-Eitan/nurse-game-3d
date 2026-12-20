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

# כל הנתיבים האפשריים של Cloud Save Player Files Admin API
CANDIDATE_LIST_URLS = [
    f"https://services.api.unity.com/cloud-save/v1/data/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}/players/{{player_id}}/files",
    f"https://services.api.unity.com/cloud-save/v1/files/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}/players/{{player_id}}/files",
    f"https://services.api.unity.com/cloud-save/v1/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}/players/{{player_id}}/files",
    f"https://services.api.unity.com/cloud-save/v1/data/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}/players/{{player_id}}/files?limit=100",
    f"https://cloud-save.services.api.unity.com/v1/data/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}/players/{{player_id}}/files",
]


def get_all_players():
    players = []
    seen_ids = set()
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


def probe_and_fetch_files(player_id):
    for template in CANDIDATE_LIST_URLS:
        url = template.format(player_id=player_id)
        try:
            resp = requests.get(url, headers=HEADERS, timeout=30)
            print(f"  [Try] {url}\n        -> status={resp.status_code} body={resp.text[:200]}", flush=True)
            if resp.status_code == 200:
                data = resp.json()
                keys = [f.get("key") for f in data.get("results", []) if f.get("key")]
                base_list_url = url.split("?")[0]
                return base_list_url, keys
        except Exception as e:
            print(f"  [Err] {url} -> {e}", flush=True)
    return None, []


def download_file(base_list_url, file_key):
    url = f"{base_list_url}/{file_key}"
    resp = requests.get(url, headers=HEADERS, timeout=30)
    print(f"  [Download] {url} -> status={resp.status_code}", flush=True)
    if resp.status_code == 200:
        return resp.text
    return None


def main():
    print(f"Fetching players...", flush=True)
    players = get_all_players()
    print(f"Found {len(players)} player(s): {players}", flush=True)

    all_shifts = []
    for player_id in players:
        print(f"\n--- Checking player: {player_id} ---", flush=True)
        base_url, file_keys = probe_and_fetch_files(player_id)
        print(f"  Found keys: {file_keys}", flush=True)
        if not base_url:
            continue

        for key in file_keys:
            raw = download_file(base_url, key)
            if not raw:
                continue
            try:
                parsed = json.loads(raw)
            except json.JSONDecodeError as e:
                print(f"  Warning: Could not parse {key}: {e}", flush=True)
                continue

            items = parsed if isinstance(parsed, list) else [parsed]
            for entry in items:
                if isinstance(entry, dict):
                    entry.setdefault("playerId", player_id)
                    entry.setdefault("fileName", key)
                    all_shifts.append(entry)

    with open("all_shifts.json", "w", encoding="utf-8") as f:
        json.dump(all_shifts, f, indent=2, ensure_ascii=False)

    print(f"\nDone! Saved {len(all_shifts)} shift record(s) to all_shifts.json.", flush=True)


if __name__ == "__main__":
    main()
