// The small pending checkpoint must survive a reload even before the next event loop tick.
// Storage access may throw in a private or sandboxed embed. Keep the Unity save path working.
mergeInto(LibraryManager.library, {
    RiggedScale_ReadSave: function (key, limit) {
        try {
            var text = window.localStorage.getItem(UTF8ToString(key));
            if (!text || text.length > limit) return 0;
            var size = lengthBytesUTF8(text) + 1;
            var data = _malloc(size);
            stringToUTF8(text, data, size);
            return data;
        } catch (error) {
            return 0;
        }
    },
    RiggedScale_WriteSave: function (key, data) {
        try {
            window.localStorage.setItem(UTF8ToString(key), UTF8ToString(data));
            return 1;
        } catch (error) {
            return 0;
        }
    }
});
