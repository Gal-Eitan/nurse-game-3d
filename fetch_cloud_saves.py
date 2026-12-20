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
CLOUD_SAVE_URL = f"https://services.api.unity.com/cloud-save/v1/data/projects/{PROJECT_ID}/environments/{ENVIRONMENT_ID}"


def get_all_players():
    """מושך את רשימת כל השחקנים דרך Player Identity Admin API עם הגנה מלולאה אינסופית."""
    players = []
    seen_ids = set()
    after = None

    for page in range(1, 51):  # מקסימום 50 עמודים (5,000 שחקנים)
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
    """מושך את רשימת הקבצים (keys) של שחקן ומדפיס לוג דיבאג."""
    url = f"{CLOUD_SAVE_URL}/players/{player_id}/files"
    resp
