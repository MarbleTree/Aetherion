import hashlib
import math
import struct
import sys


EMPTY_RESULT_CONTENT_VECTOR = (
	"aetherion.a2.window-sensitivity-result-content.v1:"
	"c6c06f2400faf5b4e6c8ca0b9bfd37c642be57be79cd6c7bdfd499ac1006db10"
)
POPULATED_RESULT_CONTENT_VECTOR = (
	"aetherion.a2.window-sensitivity-result-content.v1:"
	"c5f06d20353b2e490836229c95a502132f67a04bda09027fb57c743aa5526d2d"
)
class CanonicalWriter:
	def __init__(self, schema: str):
		self.schema = schema
		self.payload = bytearray()
		self.append_string(schema)

	def _append_field(self, kind: int, value: bytes) -> None:
		self.payload.extend(bytes((kind,)))
		self.payload.extend(struct.pack("<i", len(value)))
		self.payload.extend(value)

	def append_string(self, value: str | None) -> None:
		if value is None:
			self._append_field(0, b"")
		else:
			self._append_field(1, value.encode("utf-8", errors="strict"))

	def append_int(self, value: int | None) -> None:
		if value is None:
			self._append_field(0, b"")
		else:
			self._append_field(2, struct.pack("<i", value))

	def append_long(self, value: int) -> None:
		self._append_field(3, struct.pack("<q", value))

	def append_bool(self, value: bool) -> None:
		self._append_field(4, bytes((1 if value else 0,)))

	def append_double(self, value: float) -> None:
		if not math.isfinite(value):
			raise ValueError("identity doubles must be finite")
		self._append_field(5, struct.pack("<d", 0.0 if value == 0.0 else value))

	def append_enum(self, value: int) -> None:
		self._append_field(6, struct.pack("<i", value))

	def finish(self) -> str:
		return f"{self.schema}:{hashlib.sha256(self.payload).hexdigest()}"


def append_string(value: str) -> bytes:
	payload = value.encode("utf-8", errors="strict")
	return bytes((1,)) + struct.pack("<i", len(payload)) + payload


def append_int(value: int) -> bytes:
	payload = struct.pack("<i", value)
	return bytes((2,)) + struct.pack("<i", len(payload)) + payload


def empty_result_content_identity() -> str:
	schema = "aetherion.a2.window-sensitivity-result-content.v1"
	fields = b"".join(
		(
			append_string(schema),
			append_string("aetherion.test.numerical.v1:fixture-empty"),
			bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", 0),
			append_int(0),  # candidate count
			append_int(0),  # aggregate count
			append_int(0),  # failure count
			append_int(0),  # numerical operation evidence count
		)
	)
	return f"{schema}:{hashlib.sha256(fields).hexdigest()}"


def populated_result_content_identity() -> str:
	schema = "aetherion.a2.window-sensitivity-result-content.v1"
	fields = b"".join(
		(
			append_string(schema),
			append_string("aetherion.test.numerical.v1:fixture-populated"),
			bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", 0),  # completed
			append_int(0),  # candidate count
			append_int(0),  # aggregate count
			append_int(0),  # failure count
			append_int(1),  # operation evidence count
			append_int(-1),  # candidate ordinal
			bytes((0,)) + struct.pack("<i", 0),  # nullable configuration index
			append_string("fixture.aggregate.mean"),
			bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", 8),  # AggregateStatistics
			bytes((6,)) + struct.pack("<i", 4) + struct.pack("<i", 1),  # AttemptedSucceeded
			bytes((4,)) + struct.pack("<i", 1) + bytes((1,)),  # adapter invoked
			append_int(1),  # TensorSpace reservations
			bytes((0,)) + struct.pack("<i", 0),  # nullable observed attempts
			append_int(0),  # diagnostic references
			append_int(0),  # warning references
		)
	)
	return f"{schema}:{hashlib.sha256(fields).hexdigest()}"


if __name__ == "__main__":
	if len(sys.argv) > 1 and sys.argv[1] != "--self-check":
		raise SystemExit("usage: python a2_1_2_2a_2_identity_reference.py [--self-check]")
	empty = empty_result_content_identity()
	populated = populated_result_content_identity()
	if empty != EMPTY_RESULT_CONTENT_VECTOR or populated != POPULATED_RESULT_CONTENT_VECTOR:
		raise SystemExit("independent execution identity vector mismatch")
	print(f"empty={empty}")
	print(f"populated={populated}")
	print("2 result-content vectors passed")
