import api from './api'

export default {
    canRevert(id) {
        return api.get(`/purchases/${id}/reversal`)
    },
    revert(id) {
        return api.post(`/purchases/${id}/reversal`)
    },
    create(data) {
        return api.post('/purchases', data)
    },
    getByRawMaterial(rawMaterialId) {
        return api.get('/purchases', { params: { rawMaterialId } })
    }
}
