// X（Twitter）の投稿画面を新しいタブで開く（go-climb の GoClimbShare.jslib と同じ。2026-12-18）。
// Unity はボタンの処理をブラウザのクリックの後で行うため、そのまま window.open するとポップアップブロックで止められることがある。
// ボタンを押した時（pointerdown）にこの関数を呼び、指やマウスを離した時（ブラウザのイベントの中）に開く。
mergeInto(LibraryManager.library, {
  GoRogueShare_OpenOnRelease: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    var open = function () {
      document.removeEventListener('pointerup', open, true);
      document.removeEventListener('touchend', open, true);
      window.open(url, '_blank', 'noopener');
    };
    document.addEventListener('pointerup', open, true);
    document.addEventListener('touchend', open, true);
  }
});
