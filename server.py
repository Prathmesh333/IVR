"""Serve the offline IVR presentation on localhost; no external dependencies."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import argparse

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--port', type=int, default=8765)
    args = parser.parse_args()
    root = Path(__file__).resolve().parent / 'web'
    handler = partial(SimpleHTTPRequestHandler, directory=str(root))
    server = ThreadingHTTPServer(('127.0.0.1', args.port), handler)
    print(f'Saarthi Demo Bank: http://localhost:{args.port}', flush=True)
    print('Press Ctrl+C to stop. Audio and feedback stay on this computer.', flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        server.server_close()
