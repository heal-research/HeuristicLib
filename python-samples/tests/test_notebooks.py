from pathlib import Path

import nbformat
import pytest
from jupyter_client.kernelspec import KernelSpecManager
from jupyter_client.manager import KernelManager
from nbclient import NotebookClient

NOTEBOOKS = sorted((Path(__file__).resolve().parents[1] / "PythonInteroperability").glob("*.ipynb"))


# The notebook runs in memory, so the committed file and its outputs stay unchanged. Without kernel
# directories, the python3 kernel is ipykernel's own, which runs this interpreter and its locked packages
# instead of a kernel installed elsewhere on the machine.
@pytest.mark.parametrize("notebook", NOTEBOOKS, ids=lambda notebook: notebook.name)
def test_notebook_runs_without_errors(notebook):
    content = nbformat.read(notebook, as_version=nbformat.NO_CONVERT)
    kernel = KernelManager(kernel_name="python3", kernel_spec_manager=KernelSpecManager(kernel_dirs=[]))
    client = NotebookClient(content, km=kernel, resources={"metadata": {"path": str(notebook.parent)}})

    client.execute()
