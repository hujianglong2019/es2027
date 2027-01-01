"""Copy the shared video stream used by UILoadMoive into the Win64 player."""

import argparse
import hashlib
import shutil
import subprocess
import tempfile
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--ffmpeg", default=shutil.which("ffmpeg"))
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    if not args.ffmpeg:
        parser.error("Pass --ffmpeg with a local FFmpeg executable")
    movies = [args.assets / "Assets" / "Moive" / f"cup_logo_movie_{cup}.mp4" for cup in (501, 1501)]
    for movie in movies:
        if hashlib.sha256(movie.read_bytes()).hexdigest() != "0da70ed48c1363dee5eba89e8878a8352feedf306fd7b5087f32ad160b0e9b11":
            raise ValueError(f"Unexpected Youth Cup intro: {movie.name}")
    target = Path(__file__).resolve().parents[2] / "Assets/StreamingAssets/cyec.mp4"
    # The legacy RawImage only presents the MovieTexture. Keep the H.264 bitstream
    # intact and discard all other tracks. Never ship the two duplicate originals.
    with tempfile.TemporaryDirectory() as folder:
        out = Path(folder) / target.name
        subprocess.run([args.ffmpeg, "-nostdin", "-loglevel", "error", "-i", str(movies[0]),
                        "-map", "0:v:0", "-an", "-c:v", "copy", "-map_metadata", "-1",
                        "-movflags", "+faststart", str(out)], check=True)
        if args.write:
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(out, target)
        if not target.is_file():
            raise FileNotFoundError(target)
        # Different muxer versions may update container metadata. Compare only
        # packets after checking for the absence of an audio track.
        if b"soun" in target.read_bytes():
            raise ValueError("Unexpected audio track in Youth Cup intro")

        def packets(path):
            return subprocess.check_output([args.ffmpeg, "-nostdin", "-loglevel", "error", "-i", str(path),
                                            "-map", "0:v:0", "-c:v", "copy", "-f", "hash", "-"])

        if packets(out) != packets(target):
            raise ValueError("Youth Cup video stream changed")
        print(target.name, packets(target).decode().strip())


if __name__ == "__main__":
    main()
