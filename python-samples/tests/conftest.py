from pathlib import Path

import pytest

PUBLISH_DIR = Path(__file__).resolve().parents[2] / "src/HeuristicLib.PythonInterop/bin/Release/net10.0/publish"


def pytest_sessionstart(session):
    if not (PUBLISH_DIR / "HEAL.HeuristicLib.PythonInterop.dll").is_file():
        pytest.exit(
            "The interop assembly is not published. From the repository root, run:\n"
            "dotnet publish src/HeuristicLib.PythonInterop --configuration Release",
            returncode=1,
        )
