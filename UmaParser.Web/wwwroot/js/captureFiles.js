// Reads the file input with the browser File API. One Uint8Array comes back to .NET
// per batch instead of a JS-interop round trip for every 32 KB chunk.

const inputId = "capture-files";
const batchFiles = [];

function input() {
    return document.getElementById(inputId);
}

export function beginDrop(maxFiles) {
    const element = input();
    const files = element && element.files ? Array.from(element.files) : [];
    if (element) {
        element.value = "";
    }

    batchFiles.length = 0;
    if (files.length > maxFiles) {
        return files.length;
    }

    for (const file of files) {
        batchFiles.push(file);
    }

    return batchFiles.length;
}

export async function readSlice(start, count, maxBytes) {
    const end = Math.min(batchFiles.length, start + count);
    const slice = batchFiles.slice(start, end);
    const rows = await Promise.all(slice.map((file) => readOne(file, maxBytes)));
    return encode(rows);
}

async function readOne(file, maxBytes) {
    const name = file.name || "";
    const size = file.size;
    const modified = file.lastModified || 0;
    if (!name.toLowerCase().endsWith(".json")) {
        return { name, size, modified, bytes: null, error: "" };
    }

    if (size > maxBytes) {
        return { name, size, modified, bytes: null, error: "File exceeds the size limit." };
    }

    try {
        const bytes = new Uint8Array(await file.arrayBuffer());
        return { name, size, modified, bytes, error: "" };
    } catch (error) {
        const message = error && error.message ? error.message : String(error);
        return { name, size, modified, bytes: null, error: message };
    }
}

function encode(rows) {
    const encoder = new TextEncoder();
    const encoded = rows.map((row) => ({
        name: encoder.encode(row.name),
        error: encoder.encode(row.error || ""),
        bytes: row.bytes || new Uint8Array(0),
        size: row.size,
        modified: row.modified
    }));

    let length = 4;
    for (const row of encoded) {
        length += 4 + row.name.length + 8 + 8 + 4 + row.error.length + 4 + row.bytes.length;
    }

    const buffer = new Uint8Array(length);
    const view = new DataView(buffer.buffer);
    let offset = 0;
    view.setUint32(offset, encoded.length, true);
    offset += 4;
    for (const row of encoded) {
        view.setUint32(offset, row.name.length, true);
        offset += 4;
        buffer.set(row.name, offset);
        offset += row.name.length;
        view.setFloat64(offset, row.size, true);
        offset += 8;
        view.setFloat64(offset, row.modified, true);
        offset += 8;
        view.setUint32(offset, row.error.length, true);
        offset += 4;
        buffer.set(row.error, offset);
        offset += row.error.length;
        view.setUint32(offset, row.bytes.length, true);
        offset += 4;
        buffer.set(row.bytes, offset);
        offset += row.bytes.length;
    }

    return toLatin1(buffer);
}

function toLatin1(bytes) {
    const parts = [];
    const chunk = 8192;
    for (let i = 0; i < bytes.length; i += chunk) {
        parts.push(String.fromCharCode.apply(null, bytes.subarray(i, Math.min(i + chunk, bytes.length))));
    }

    return parts.join("");
}
