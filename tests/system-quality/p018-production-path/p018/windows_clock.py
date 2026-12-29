from __future__ import annotations

"""Read-only Windows QPC/UTC clock adapter; does not inspect or interact with a desktop."""

import argparse
import ctypes
import json
import os
from ctypes import wintypes

from .collector_core import QpcUtcAnchor

_FILETIME_UNIX_EPOCH = 116444736000000000


class _FILETIME(ctypes.Structure):
    _fields_ = [("dwLowDateTime", wintypes.DWORD), ("dwHighDateTime", wintypes.DWORD)]


def _kernel32():
    if os.name != "nt":
        raise OSError("Windows QPC adapter is available only on Windows")
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel.QueryPerformanceCounter.argtypes = [ctypes.POINTER(ctypes.c_longlong)]
    kernel.QueryPerformanceCounter.restype = wintypes.BOOL
    kernel.QueryPerformanceFrequency.argtypes = [ctypes.POINTER(ctypes.c_longlong)]
    kernel.QueryPerformanceFrequency.restype = wintypes.BOOL
    kernel.GetSystemTimePreciseAsFileTime.argtypes = [ctypes.POINTER(_FILETIME)]
    kernel.GetSystemTimePreciseAsFileTime.restype = None
    return kernel


def _qpc(kernel) -> int:
    value = ctypes.c_longlong()
    if not kernel.QueryPerformanceCounter(ctypes.byref(value)):
        raise ctypes.WinError(ctypes.get_last_error())
    if value.value <= 0:
        raise RuntimeError("QueryPerformanceCounter returned a non-positive value")
    return value.value


def _utc_ns(kernel) -> int:
    value = _FILETIME()
    kernel.GetSystemTimePreciseAsFileTime(ctypes.byref(value))
    ticks = (int(value.dwHighDateTime) << 32) | int(value.dwLowDateTime)
    unix_ticks = ticks - _FILETIME_UNIX_EPOCH
    if unix_ticks <= 0:
        raise RuntimeError("Precise system clock returned an invalid FILETIME")
    return unix_ticks * 100


def capture_qpc_utc_anchor(drift_ppm_bound: int = 100) -> QpcUtcAnchor:
    """Bracket a precise UTC sample with QPC reads and retain uncertainty."""
    kernel = _kernel32()
    frequency = ctypes.c_longlong()
    if not kernel.QueryPerformanceFrequency(ctypes.byref(frequency)):
        raise ctypes.WinError(ctypes.get_last_error())
    if frequency.value <= 0:
        raise RuntimeError("QueryPerformanceFrequency returned a non-positive value")
    before = _qpc(kernel)
    utc_midpoint_ns = _utc_ns(kernel)
    after = _qpc(kernel)
    return QpcUtcAnchor.bracketed(
        before, utc_midpoint_ns, after, frequency.value,
        drift_ppm_bound=drift_ppm_bound,
    )


def self_test() -> dict:
    first = capture_qpc_utc_anchor()
    second = capture_qpc_utc_anchor()
    if second.qpc_midpoint <= first.qpc_midpoint:
        raise RuntimeError("QPC midpoint did not advance between anchors")
    estimate = second.convert(second.qpc_midpoint)
    if estimate.uncertainty_ns < second.uncertainty_ns or estimate.utc_ns <= 0:
        raise RuntimeError("QPC/UTC anchor uncertainty or epoch is invalid")
    return {
        "status": "PASS",
        "adapter": "QueryPerformanceCounter+GetSystemTimePreciseAsFileTime",
        "qpc_frequency": second.frequency,
        "anchor_uncertainty_ns": second.uncertainty_ns,
        "sample_uncertainty_ns": estimate.uncertainty_ns,
        "clock_ordering": "QPC",
        "desktop_capture": False,
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if not args.self_test:
        parser.error("--self-test is required")
    print(json.dumps(self_test(), sort_keys=True))


if __name__ == "__main__":
    main()
