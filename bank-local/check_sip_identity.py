"""Check the running HR demo's SIP registration allowlist."""
import argparse
import socket
import uuid

def register(host, identity):
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.settimeout(3)
        sock.connect((host, 5060))
        ip, port = sock.getsockname()
        call_id = uuid.uuid4().hex
        branch = "z9hG4bK" + uuid.uuid4().hex
        uri = f"sip:{identity}@{host}"
        message = (
            f"REGISTER sip:{host}:5060 SIP/2.0\r\n"
            f"Via: SIP/2.0/UDP {ip}:{port};branch={branch};rport\r\n"
            f"From: <{uri}>;tag={call_id}\r\n"
            f"To: <{uri}>\r\n"
            f"Call-ID: {call_id}\r\nCSeq: 1 REGISTER\r\n"
            f"Contact: <sip:{identity}@{ip}:{port}>\r\n"
            "Expires: 0\r\nMax-Forwards: 70\r\nContent-Length: 0\r\n\r\n"
        )
        sock.send(message.encode("ascii"))
        return sock.recv(8192).decode("ascii").splitlines()[0]

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("host")
    host = parser.parse_args().host
    for token in ("hr-demo-101", "hr-demo-102", "unknown"):
        print(token, register(host, token))
