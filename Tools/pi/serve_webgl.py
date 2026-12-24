#!/usr/bin/env python3
"""
Unity WebGL (Brotli / Gzip / WASM) 로컬 정적 서버.
표준 http.server와 달리 .br / .gz 파일에 올바른 Content-Encoding 및 MIME 타입을 설정한다.
"""
import http.server
import os
import socketserver
import sys

PORT = int(sys.argv[1]) if len(sys.argv) > 1 else 8000
ROOT = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else os.getcwd()


class UnityWebGLHandler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)

    def end_headers(self):
        path = self.path.split("?", 1)[0]
        if path.endswith(".br"):
            self.send_header("Content-Encoding", "br")
        elif path.endswith(".gz"):
            self.send_header("Content-Encoding", "gzip")
        self.send_header("Cache-Control", "no-cache")
        super().end_headers()

    def guess_type(self, path):
        base = path
        if base.endswith(".br"):
            base = base[:-3]
        elif base.endswith(".gz"):
            base = base[:-3]

        if base.endswith(".wasm"):
            return "application/wasm"
        if base.endswith(".js"):
            return "application/javascript"
        if base.endswith(".data"):
            return "application/octet-stream"
        if base.endswith(".json"):
            return "application/json"
        return super().guess_type(base)


class ReusableTCPServer(socketserver.ThreadingTCPServer):
    allow_reuse_address = True


if __name__ == "__main__":
    with ReusableTCPServer(("127.0.0.1", PORT), UnityWebGLHandler) as httpd:
        print(f"[MiriStation] Serving {ROOT} on http://localhost:{PORT}", flush=True)
        httpd.serve_forever()
