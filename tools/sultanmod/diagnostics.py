from dataclasses import dataclass

ERROR = "ERROR"
WARN = "WARN"
INFO = "INFO"

@dataclass
class Issue:
    level: str
    path: str
    message: str

    def __str__(self) -> str:
        return "[%s] %s: %s" % (self.level, self.path, self.message)
