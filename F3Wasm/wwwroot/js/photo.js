// Photo attendance: shrink the photo, draw the label, and hand it to the phone.
window.f3Photo = (() => {
    const MAX = 2048; // keeps the upload near 1 MB, well under Lambda's 6 MB limit
    // Fonts the label designer may use. Keep in step with LabelDesigner.cs in the backend.
    const FONTS = {
        'Bebas Neue': 'BebasNeue-Regular', 'Anton': 'Anton-Regular', 'Black Ops One': 'BlackOpsOne-Regular',
        'Permanent Marker': 'PermanentMarker-Regular', 'Creepster': 'Creepster-Regular', 'Pacifico': 'Pacifico-Regular',
        'Mountains of Christmas': 'MountainsofChristmas-Bold', 'Bangers': 'Bangers-Regular'
    };
    let photo, labeled, url, logos = []; // logos: { key: "region" or "site", image }

    const show = blob => {
        if (url) URL.revokeObjectURL(url);
        return url = URL.createObjectURL(blob);
    };
    const toBlob = canvas => new Promise((done, fail) =>
        canvas.toBlob(blob => blob ? done(blob) : fail(new Error('Could not save the photo')), 'image/jpeg', .9));
    const open = async src => {
        const image = new Image();
        image.src = src;
        await image.decode();
        return image;
    };

    // Draws each logo where the design put it, or in a free corner away from faces.
    const drawLogos = (c, faces, svg) => {
        const W = photo.width, H = photo.height, pad = Math.round(W * .025), taken = [...faces];
        const spots = svg && new DOMParser().parseFromString(svg, 'image/svg+xml');
        const overlap = ([x, y, w, h]) => taken.reduce((sum, [a, b, p, q]) =>
            sum + Math.max(0, Math.min(x + w, a + p) - Math.max(x, a)) * Math.max(0, Math.min(y + h, b + q) - Math.max(y, b)), 0);
        const placed = logos.map(({ key, image }) => {
            const fit = (w, h) => {
                const scale = Math.min(w / image.naturalWidth, h / image.naturalHeight);
                return [image.naturalWidth * scale, image.naturalHeight * scale];
            };
            const rect = spots?.querySelector(`[data-logo="${key}"]`);
            const [x, y, w, h] = ['x', 'y', 'width', 'height'].map(name => parseFloat(rect?.getAttribute(name)));
            if (w >= W * .03 && h >= H * .03 && x >= 0 && y >= 0 && x + w <= W && y + h <= H) {
                const [lw, lh] = fit(w, h);
                const box = [x + (w - lw) / 2, y + (h - lh) / 2, lw, lh];
                taken.push(box);
                return { image, box };
            }
            return { image, key, size: fit(W * .3, H * .18) };
        });
        for (const logo of placed) {
            if (!logo.box) {
                const [w, h] = logo.size, left = pad, right = W - w - pad, top = pad, bottom = H - h - pad;
                const sides = logo.key === 'region' ? [left, right] : [right, left];
                const corners = sides.flatMap(x => [[x, bottom, w, h], [x, top, w, h]]);
                logo.box = corners.reduce((best, corner) => overlap(corner) < overlap(best) ? corner : best);
                taken.push(logo.box);
            }
            c.drawImage(logo.image, ...logo.box);
        }
    };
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

        // Shrinks a logo file to a small PNG, which keeps a clear background clear.
        async readLogo(input) {
            const file = input.files[0];
            input.value = '';
            const image = await open(URL.createObjectURL(file));
            const scale = Math.min(1, 600 / Math.max(image.naturalWidth, image.naturalHeight));
            const canvas = document.createElement('canvas');
            [canvas.width, canvas.height] = [Math.round(image.naturalWidth * scale), Math.round(image.naturalHeight * scale)];
            canvas.getContext('2d').drawImage(image, 0, 0, canvas.width, canvas.height);
            URL.revokeObjectURL(image.src);
            return canvas.toDataURL('image/png').split(',')[1];
        },

        async setLogos(list) {
            logos = await Promise.all(list.map(async ({ key, image }) => ({ key, image: await open('data:image/png;base64,' + image) })));
        },

        // The bar goes below the photo so it never covers anyone.
        async label(ao, details, count, faces) {
            const w = photo.width, bar = Math.round(w * .13), pad = Math.round(w * .035);
            const canvas = document.createElement('canvas');
            canvas.width = w;
            canvas.height = photo.height + bar;
            const c = canvas.getContext('2d');
            c.drawImage(photo, 0, 0);
            drawLogos(c, faces);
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

        // All the designer learns about the photo and logos: their shape, and how light or dark each area is, 6 across by 5 down.
        layout() {
            const small = document.createElement('canvas');
            [small.width, small.height] = [6, 5];
            const c = small.getContext('2d');
            c.imageSmoothingQuality = 'high';
            c.drawImage(photo, 0, 0, 6, 5);
            const d = c.getImageData(0, 0, 6, 5).data;
            const light = [0, 1, 2, 3, 4].map(y => [0, 1, 2, 3, 4, 5].map(x => {
                const i = (y * 6 + x) * 4;
                return Math.round(d[i] * .3 + d[i + 1] * .59 + d[i + 2] * .11);
            }));
            return { width: photo.width, height: photo.height, light, logos: logos.map(({ key, image }) => ({ key, shape: image.naturalWidth / image.naturalHeight })) };
        },

        // Draws the design over the plain photo. Returns null, changing nothing, if it hides most of the photo,
        // or if it covers a face and coverOk is false.
        async design(svg, faces, coverOk) {
            let css = '';
            for (const [name, file] of Object.entries(FONTS).filter(([name]) => svg.includes(name))) {
                const font = await (await fetch(`/fonts/${file}.ttf`)).blob();
                const data = await new Promise(done => {
                    const reader = new FileReader();
                    reader.onload = () => done(reader.result);
                    reader.readAsDataURL(font);
                });
                css += `@font-face{font-family:'${name}';src:url(${data})}`; // an SVG drawn as an image can't load files
            }
            const image = new Image();
            image.src = URL.createObjectURL(new Blob([svg.replace('>', `><style>${css}</style>`)], { type: 'image/svg+xml' }));
            await image.decode();
            await new Promise(done => setTimeout(done, 300)); // fonts inside the SVG can land just after decode

            const canvas = document.createElement('canvas');
            [canvas.width, canvas.height] = [photo.width, photo.height];
            const c = canvas.getContext('2d', { willReadFrequently: true });
            c.drawImage(image, 0, 0, canvas.width, canvas.height);
            drawLogos(c, faces, svg);
            const covered = ([x, y, w, h], alpha, share) => {
                const d = c.getImageData(x, y, Math.max(1, w), Math.max(1, h)).data;
                let solid = 0;
                for (let i = 3; i < d.length; i += 4) if (d[i] > alpha) solid++;
                return solid > d.length / 4 * share;
            };
            URL.revokeObjectURL(image.src);
            if (covered([0, 0, canvas.width, canvas.height], 150, .6)) return null;
            if (!coverOk && faces.some(face => covered(face, 90, .04))) return null;

            const final = document.createElement('canvas');
            [final.width, final.height] = [photo.width, photo.height];
            const f = final.getContext('2d');
            f.drawImage(photo, 0, 0);
            if (svg.includes('data-photo="bw"')) {
                f.globalCompositeOperation = 'saturation';
                f.fillStyle = '#808080';
                f.fillRect(0, 0, final.width, final.height);
                f.globalCompositeOperation = 'source-over';
            }
            f.drawImage(canvas, 0, 0);
            labeled = new File([await toBlob(final)], labeled.name, { type: 'image/jpeg' });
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
