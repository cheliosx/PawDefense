mergeInto(LibraryManager.library, {
    PawRead: function (slot) {
        try {
            var key = 'paw.save.0.4.0.' + (1 + Math.floor(slot / 2)) + '.' + (slot % 2);
            var text = typeof wx !== 'undefined' ? wx.getStorageSync(key) : localStorage.getItem(key);
            if (text == null) text = '';
            if (typeof text !== 'string') return 0;
            var length = lengthBytesUTF8(text) + 1;
            var buffer = _malloc(length);
            stringToUTF8(text, buffer, length);
            return buffer;
        } catch (error) { return 0; }
    },
    PawWrite: function (slot, data) {
        try {
            var key = 'paw.save.0.4.0.' + (1 + Math.floor(slot / 2)) + '.' + (slot % 2);
            var text = UTF8ToString(data);
            if (typeof wx !== 'undefined') wx.setStorageSync(key, text);
            else localStorage.setItem(key, text);
            return 1;
        } catch (error) { return 0; }
    }
});
