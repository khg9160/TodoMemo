# 사용 설명서 다시 만들기

앱 화면이 바뀌면 아래 순서로 실행합니다. 완성본은 `manual/할일메모_사용법.pdf`에 저장됩니다.
캡처는 예시 데이터로만 하며, 내 할 일은 읽지도 쓰지도 않습니다.

```bash
powershell -ExecutionPolicy Bypass -File build.ps1 -Test   # 촬영 기능이 든 시험용 앱
bash manual/capture.sh                                     # 화면 캡처 (Git Bash)
python manual/build_manual.py                              # PDF 와 확인용 이미지(manual/out)
```

- 필요한 것: Python 3 과 `numpy scipy pillow pymupdf`, Microsoft Edge
- `capture/*.txt`: 장면별 조작 순서, `capture/*.data`: 예시 할 일
- `kit.py`: 쪽지, 돋보기, 클릭 표시 같은 부품, `build_manual.py`: 쪽별 내용, `paper.py`: 종이와 그림자
- 글꼴: 나눔펜, 고운돋움, 나눔고딕 (모두 OFL, `fonts/` 에 라이선스 포함)
