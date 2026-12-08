#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
《血肉拼装塔》埋点接收端（零依赖参考实现 — 仅用 Python 3 标准库）

启动:
    python3 analytics_server.py --port 8787 --data ./data

协议（与 Unity 端 AnalyticsSystem.BuildEnvelope 对应）:
    POST /analytics
    Content-Type: application/json
    {
      "device_id": "…", "session_id": "…", "app_ver": "…",
      "platform": "Android", "sent_at": "…",
      "events": [ {"t":"…","e":"run_start", …}, … ]     ← 每条为完整 JSON 事件
    }
    响应: {"ok": true, "accepted": N}

落库:
    data/events_YYYY-MM-DD.jsonl   — 每行一条完整事件（含信封公共字段）, 直接可被
                                     pandas/Metabase/ jq 消费:  jq -c '._device' 等
    data/devices.json              — device_id → 首见时间/最近时间/平台/版本 汇总

生产化提示（上量前必做）:
    1. 挂 HTTPS 反向代理（nginx/caddy）— 本服务仅 HTTP
    2. 加共享密钥校验（header X-Analytics-Key, 与 Unity 端 SetRequestHeader 对齐）
    3. 换 SQLite/Postgres 落库（现在是 append-only JSONL, 亿级事件需要分区）
    4. 加 /daily 聚合端点或 Metabase 直连 JSONL/DB
"""
import argparse
import datetime as dt
import json
import os
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

_args = None
_lock = threading.Lock()
_devices = {}


def _today():
    return dt.date.today().isoformat()


class Handler(BaseHTTPRequestHandler):
    def _send(self, code, obj):
        body = json.dumps(obj, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path.startswith("/health"):
            self._send(200, {"ok": True, "service": "analytics", "today": _today()})
        else:
            self._send(404, {"ok": False, "error": "not found"})

    def do_POST(self):
        if not self.path.startswith("/analytics"):
            self._send(404, {"ok": False, "error": "not found"})
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
            if length <= 0 or length > 5 * 1024 * 1024:   # 上限 5MB/批
                self._send(400, {"ok": False, "error": "bad size"})
                return
            payload = json.loads(self.rfile.read(length).decode("utf-8"))
            events = payload.get("events")
            device_id = str(payload.get("device_id", "unknown"))[:64]
            if not isinstance(events, list) or not events:
                self._send(400, {"ok": False, "error": "empty events"})
                return

            os.makedirs(_args.data, exist_ok=True)
            common = {
                "_device": device_id,
                "_session": str(payload.get("session_id", ""))[:64],
                "_app_ver": str(payload.get("app_ver", ""))[:32],
                "_platform": str(payload.get("platform", ""))[:32],
                "_received": dt.datetime.utcnow().isoformat(),
            }

            with _lock:
                with open(os.path.join(_args.data, f"events_{_today()}.jsonl"), "a", encoding="utf-8") as f:
                    for ev in events:
                        if isinstance(ev, dict):
                            ev.update(common)
                            f.write(json.dumps(ev, ensure_ascii=False, separators=(",", ":")) + "\n")

                d = _devices.setdefault(device_id, {
                    "first_seen": _today(), "last_seen": _today(),
                    "platform": common["_platform"], "app_ver": common["_app_ver"],
                    "events": 0, "sessions": set(),
                })
                d["last_seen"] = _today()
                d["app_ver"] = common["_app_ver"]
                d["events"] += len(events)
                if common["_session"]:
                    d["sessions"].add(common["_session"])
                # sessions 是 set（嵌套在内层 dict）, 序列化前逐设备转列表
                summary = {}
                for did_, d_ in _devices.items():
                    s = dict(d_)
                    s["sessions"] = sorted(s.get("sessions", set()))
                    summary[did_] = s
                with open(os.path.join(_args.data, "devices.json"), "w", encoding="utf-8") as f:
                    json.dump(summary, f, ensure_ascii=False, indent=1)

            self._send(200, {"ok": True, "accepted": len(events)})
        except json.JSONDecodeError:
            self._send(400, {"ok": False, "error": "bad json"})
        except Exception as e:   # noqa: BLE001 — 接收端尽力而为, 永不 500 崩给客户端
            self._send(500, {"ok": False, "error": str(e)[:200]})

    def log_message(self, fmt, *args):   # 静默默认访问日志
        pass


def main():
    global _args
    p = argparse.ArgumentParser(description="Parasite Tower analytics receiver")
    p.add_argument("--port", type=int, default=8787)
    p.add_argument("--data", default="./data", help="落库目录（JSONL 按日分文件）")
    _args = p.parse_args()
    srv = ThreadingHTTPServer(("0.0.0.0", _args.port), Handler)
    print(f"[analytics] listening on :{_args.port}  →  data dir: {os.path.abspath(_args.data)}")
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        print("\n[analytics] shutdown")


if __name__ == "__main__":
    main()
