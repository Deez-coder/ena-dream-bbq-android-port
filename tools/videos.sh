#!/usr/bin/env bash
# Turns some of the player's own VP8 videos into H.264, which phones decode in their video chip, for "ena-convert pack --videos". PC stand-in for what the launcher will do on the phone.
# Usage: [CRF=16 PRESET=slow] tools/videos.sh <folder with .webm> <out folder> <clip> [clip ...]
# See-through videos (alpha_mode in the file) become twice as wide, <clip>.split.mp4: colour on the left, alpha on the right as limited-range grey (16..235). Unity's own layout, read from what the editor writes
# with "Keep Alpha" and H.264 (2021.3.45f2); its player puts the two together when the clip's m_HasSplitAlpha is set. The others become <clip>.mp4.
# Colours: Unity turns VP8 into RGB with BT.601 whatever the file says. For H.264 the Windows player obeys the file's label, but a Galaxy S24 read a 960x540 file labelled BT.601 as BT.709 and a 256x256 one as BT.601:
# it goes by size there and ignores the label (19 test files: 256x256 is 601, 960x540 and up 709). So small opaque ones (up to 720x576) keep their values and are labelled 601 (6), larger ones are converted to 709 and labelled 709 (1).
# See-through ones it always read as 601, whatever the size (1920, 2560, 3840 wide) and the label (709, 601, none): they keep their values and are labelled 601, which is right on Windows too.
# The label is written with h264_metadata: ffmpeg's -colorspace options convert the values a second time and write only a part of it.
s="$1"; o="$2"; shift 2; mkdir -p "$o"; bad=0
c() { ffprobe -v error -select_streams v:0 -count_packets -show_entries stream=nb_read_packets -of csv=p=0 "$1" | tr -d '\r,'; }
for n in "$@"; do
  IFS=, read w h < <(ffprobe -v error -select_streams v:0 -show_entries stream=width,height -of csv=p=0 "$s/$n.webm" | tr -d '\r'); alpha=$(ffprobe -v error -select_streams v:0 -show_entries stream_tags -of default=nw=1 "$s/$n.webm" | grep -ci 'alpha_mode=1')
  out="$o/$n.mp4"; W=$w; [ $alpha = 0 ] || { out="$o/$n.split.mp4"; W=$((w * 2)); }
  f=null; l=6; if [ $alpha = 0 ] && { [ $w -gt 720 ] || [ $h -gt 576 ]; }; then f="scale=in_color_matrix=bt601:out_color_matrix=bt709:in_range=tv:out_range=tv:flags=accurate_rnd+full_chroma_int"; l=1; fi
  if [ $alpha = 0 ]; then g="[0:v:0]$f,format=yuv420p,setparams=colorspace=unknown:range=tv[v]"
  else g="[0:v:0]split[a][b];[a]format=yuv420p,$f,setparams=colorspace=unknown:range=tv[c];[b]alphaextract,format=yuvj420p,scale=in_range=pc:out_range=tv,format=yuv420p,setparams=colorspace=unknown:range=tv[d];[c][d]hstack[v]"; fi
  ffmpeg -v error -y -c:v libvpx -i "$s/$n.webm" -filter_complex "$g" -map "[v]" -an -c:v libx264 -profile:v high -preset ${PRESET:-slow} -crf ${CRF:-16} -bf 0 -refs 3 -g 48 -pix_fmt yuv420p \
    -bsf:v h264_metadata=colour_primaries=$l:transfer_characteristics=$l:matrix_coefficients=$l:video_full_range_flag=0 -movflags +faststart -f mp4 "$out.part" || { echo "$n: FAILED"; bad=1; continue; }
  a=$(c "$s/$n.webm"); b=$(c "$out.part"); if [ "$a" = "$b" ]; then mv "$out.part" "$out"; echo "$n: $a pictures ${W}x$h, $(stat -c %s "$s/$n.webm") -> $(stat -c %s "$out") bytes"; else echo "$n: FAILED, $a pictures became $b"; bad=1; fi
done
exit $bad
