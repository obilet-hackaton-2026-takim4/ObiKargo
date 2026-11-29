#!/usr/bin/env python3
"""Submit one Higgsfield generation through the MCP server, wait for it and download the result.

Usage:
  hfgen.py image <out-path> '<params-json>'
  hfgen.py video <out-path> '<params-json>'

params is the `params` object of the matching generate_* tool (model, prompt, ...).
Prints the job id, the final status text and the downloaded file.
"""

import json
import pathlib
import sys
import time
import urllib.request

import hfmcp

MEDIA_EXT = (".png", ".jpg", ".jpeg", ".webp", ".gif", ".mp4", ".webm", ".mov")
DONE = ("completed", "failed", "error", "cancelled", "canceled")


def find_ids(obj, out):
    if isinstance(obj, dict):
        for key, value in obj.items():
            if key in ("job_id", "jobId", "id", "generation_id") and isinstance(value, str) and len(value) > 10:
                out.add(value)
            else:
                find_ids(value, out)
    elif isinstance(obj, list):
        for value in obj:
            find_ids(value, out)


def find_urls(obj, out):
    if isinstance(obj, dict):
        for value in obj.values():
            find_urls(value, out)
    elif isinstance(obj, list):
        for value in obj:
            find_urls(value, out)
    elif isinstance(obj, str) and obj.startswith("http"):
        path = obj.split("?")[0].lower()
        if path.endswith(MEDIA_EXT) or "/result" in path or "output" in path:
            out.append(obj)


def main(argv):
    kind, out_path, params = argv[1], argv[2], json.loads(argv[3])
    client = hfmcp.Client()
    res = client.rpc("tools/call", {"name": f"generate_{kind}", "arguments": {"params": params}})
    result = (res or {}).get("result") or {}
    if res is None or "error" in res or result.get("isError"):
        print("SUBMIT FAILED:", hfmcp.text_of(result)[:1500], json.dumps((res or {}).get("error")))
        sys.exit(4)
    structured = hfmcp.structured(result) or {}
    ids = set()
    find_ids(structured, ids)
    print("submitted jobs:", sorted(ids), flush=True)
    print(hfmcp.text_of(result)[:500], flush=True)
    if not ids:
        print("STRUCTURED", json.dumps(structured)[:1500])
        sys.exit(5)
    deadline = time.time() + 1200
    urls = []
    final = {}
    while time.time() < deadline:
        for job_id in sorted(ids):
            if final.get(job_id) in DONE:
                continue
            status_res = client.rpc("tools/call", {"name": "job_status", "arguments": {"jobId": job_id}})
            status_struct = hfmcp.structured((status_res or {}).get("result")) or {}
            status_text = hfmcp.text_of((status_res or {}).get("result"))
            status = str(status_struct.get("status") or status_struct.get("state") or "")
            find_urls(status_struct, urls)
            if status in DONE or any(word in status_text.lower() for word in ("completed", "failed", "error")):
                final[job_id] = status if status in DONE else "completed"
                print(f"{job_id}: {status or 'done'}", flush=True)
                print(status_text[:700], flush=True)
                if not urls:
                    print("STRUCTURED", json.dumps(status_struct)[:1500])
            else:
                wait = status_struct.get("poll_after_seconds") or 6
                print(f"{job_id}: {status or 'running'} (wait {wait}s)", flush=True)
                time.sleep(float(wait))
        if all(final.get(job_id) in DONE for job_id in ids):
            break
    if not urls:
        print("NO RESULT URL")
        sys.exit(6)
    urls = [u for u in dict.fromkeys(urls) if u.split("?")[0].lower().endswith(".mp4" if kind == "video" else MEDIA_EXT)]
    print("urls:", urls, flush=True)
    target = pathlib.Path(out_path)
    target.parent.mkdir(parents=True, exist_ok=True)
    with urllib.request.urlopen(urllib.request.Request(urls[0], headers={"User-Agent": "Mozilla/5.0 obikargo-pitch/1.0"}), timeout=300) as resp:
        data = resp.read()
    target.write_bytes(data)
    print(f"downloaded {len(data)} bytes -> {target}")


if __name__ == "__main__":
    main(sys.argv)
