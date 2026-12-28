// Photo attendance: shrink the photo, draw the label, and hand it to the phone.
window.f3Photo = (() => {
    const MAX = 2048; // keeps the upload near 1 MB, well under Lambda's 6 MB limit
    let photo, labeled, url;

    const show = blob => {
        if (url) URL.revokeObjectURL(url);
        return url = URL.createObjectURL(blob);
    };
    const toBlob = canvas => new Promise(done => canvas.toBlob(done, 'image/jpeg', .9));
    const flash = (button, text) => {
        const before = button.textContent;
        button.textContent = text;
        setTimeout(() => button.textContent = before, 2500);
    };
    const download = () => {
        const a = document.createElement('a');
        a.href = URL.createObjectURL(labeled);
        a.download = labeled.name;
        a.click();
    };

    return {
        show: id => document.getElementById(id)?.scrollIntoView({ block: 'center', behavior: 'smooth' }),
        getPasscode: region => localStorage.getItem('f3-photo-' + region),
        setPasscode: (region, passcode) => localStorage.setItem('f3-photo-' + region, passcode),

        async read(input) {
            const file = input.files[0];
            input.value = '';
            const image = new Image();
            image.src = URL.createObjectURL(file);
            await image.decode(); // the browser turns it upright and handles HEIC on iPhone
            const scale = Math.min(1, MAX / Math.max(image.naturalWidth, image.naturalHeight));
            photo = document.createElement('canvas');
            photo.width = Math.round(image.naturalWidth * scale);
            photo.height = Math.round(image.naturalHeight * scale);
            photo.getContext('2d').drawImage(image, 0, 0, photo.width, photo.height);
            URL.revokeObjectURL(image.src);
            show(await toBlob(photo));
            return photo.toDataURL('image/jpeg', .9).split(',')[1];
        },

        url: () => url,

        // The bar goes below the photo so it never covers anyone.
        async label(ao, details, count) {
            const w = photo.width, bar = Math.round(w * .13), pad = Math.round(w * .035);
            const canvas = document.createElement('canvas');
            canvas.width = w;
            canvas.height = photo.height + bar;
            const c = canvas.getContext('2d');
            c.drawImage(photo, 0, 0);
            c.fillStyle = '#080527';
            c.fillRect(0, photo.height, w, bar);
            const text = (words, x, y, size, weight, color, room) => {
                do c.font = `${weight} ${size}px "Helvetica Neue", Helvetica, Arial, sans-serif`;
                while (c.measureText(words).width > room && --size > 10);
                c.fillStyle = color;
                c.fillText(words, x, photo.height + y);
                return c.measureText(words).width;
            };
            c.textAlign = 'right';
            const used = text(count, w - pad, bar * .63, bar * .38, 800, '#fff', w * .35);
            c.textAlign = 'left';
            text(ao, pad, bar * .46, bar * .34, 800, '#fff', w - used - pad * 3);
            text(details, pad, bar * .79, bar * .22, 400, '#d5dcf0', w - used - pad * 3);
            labeled = new File([await toBlob(canvas)], `${ao} ${details.split('.')[0]}.jpg`.replace(/[^\w .-]/g, ''), { type: 'image/jpeg' });
            return show(labeled);
        },

        async share(button) {
            navigator.clipboard?.writeText(document.getElementById('photo-names').innerText).catch(() => { });
            if (!navigator.canShare?.({ files: [labeled] })) {
                download();
                return flash(button, 'Photo saved, names copied');
            }
            try {
                await navigator.share({ files: [labeled] });
            } catch (e) {
                if (e.name !== 'AbortError') download();
            }
        },

        save: download,

        async copy(text, button) {
            try {
                await navigator.clipboard.writeText(text);
                flash(button, 'Copied');
            } catch {
                flash(button, 'Copy failed. Press and hold to copy.');
            }
        }
    };
})();
