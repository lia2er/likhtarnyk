// Міст до сторінки гри: хмарне збереження Telegram. В інших місцях page.cloud немає, і виклики нічого не роблять.
mergeInto(LibraryManager.library, {
  PageCloudLoad: function () {
    var text = (window.page && window.page.cloudSave) || "";
    var size = lengthBytesUTF8(text) + 1, buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },
  PageAccount: function () {
    var text = (window.page && window.page.account) || "";
    var size = lengthBytesUTF8(text) + 1, buffer = _malloc(size);
    stringToUTF8(text, buffer, size);
    return buffer;
  },
  PageCloudSave: function (text) {
    if (window.page && window.page.saveToCloud) window.page.saveToCloud(UTF8ToString(text));
  }
});
