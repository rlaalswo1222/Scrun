using System.Runtime.CompilerServices;

// 서버 대조 시험(Editor/ParityRunner)이 중간 결과(글자 영역·모델 입력)를 본다
[assembly: InternalsVisibleTo("Scrun.ConsoleOcr.Editor")]
// 앱 시험(Scrun.App.Tests ConsoleOcrGhostTests)이 7세그먼트 글자 거르기(SegReader.ReadBoxes)를 모델 없이 본다
[assembly: InternalsVisibleTo("Scrun.App.Tests")]
